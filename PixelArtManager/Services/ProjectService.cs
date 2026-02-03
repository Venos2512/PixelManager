using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using PixelArtManager.Models;

namespace PixelArtManager.Services
{
    public class ProjectService
    {
        private readonly ImageAnalyzerService _imageAnalyzer;
        private const string ProjectFileName = "project.json";

        public ProjectService(ImageAnalyzerService imageAnalyzer)
        {
            _imageAnalyzer = imageAnalyzer;
        }

        public Project CreateProject(string folderPath, string name)
        {
            var project = new Project
            {
                Name = name,
                FolderPath = folderPath,
                CreatedDate = DateTime.Now,
                ModifiedDate = DateTime.Now
            };

            SaveProject(project);
            return project;
        }

        public Project? LoadProject(string folderPath)
        {
            var projectFilePath = Path.Combine(folderPath, ProjectFileName);
            
            if (File.Exists(projectFilePath))
            {
                try
                {
                    var json = File.ReadAllText(projectFilePath);
                    var project = JsonConvert.DeserializeObject<Project>(json);
                    if (project != null)
                    {
                        project.FolderPath = folderPath;
                        return project;
                    }
                }
                catch
                {
                    // Return new project if loading fails
                }
            }

            // Create new project from folder
            return new Project
            {
                Name = Path.GetFileName(folderPath) ?? "Unnamed Project",
                FolderPath = folderPath,
                CreatedDate = Directory.GetCreationTime(folderPath),
                ModifiedDate = DateTime.Now
            };
        }

        public void SaveProject(Project project)
        {
            var projectFilePath = Path.Combine(project.FolderPath, ProjectFileName);
            project.ModifiedDate = DateTime.Now;

            try
            {
                if (!Directory.Exists(project.FolderPath))
                {
                    Directory.CreateDirectory(project.FolderPath);
                }

                var json = JsonConvert.SerializeObject(project, Formatting.Indented, new JsonSerializerSettings
                {
                    ReferenceLoopHandling = ReferenceLoopHandling.Ignore
                });
                File.WriteAllText(projectFilePath, json);
            }
            catch (Exception ex)
            {
                throw new Exception($"Failed to save project: {ex.Message}", ex);
            }
        }

        public void DeleteProject(Project project)
        {
            var projectFilePath = Path.Combine(project.FolderPath, ProjectFileName);
            
            try
            {
                if (File.Exists(projectFilePath))
                {
                    File.Delete(projectFilePath);
                }
            }
            catch (Exception ex)
            {
                throw new Exception($"Failed to delete project file: {ex.Message}", ex);
            }
        }

        public List<PixelArtImage> ScanProjectImages(string folderPath, string? projectName = null)
        {
            var images = new List<PixelArtImage>();
            
            if (!Directory.Exists(folderPath)) return images;

            try
            {
                var pngFiles = Directory.GetFiles(folderPath, "*.png", SearchOption.AllDirectories);
                
                foreach (var file in pngFiles)
                {
                    var image = _imageAnalyzer.AnalyzeImage(file);
                    image.ProjectName = projectName ?? Path.GetFileName(folderPath) ?? "Unknown";
                    images.Add(image);
                }
            }
            catch
            {
                // Return partial results
            }

            return images;
        }

        public async Task<List<PixelArtImage>> ScanProjectImagesAsync(string folderPath, string? projectName = null, IProgress<int>? progress = null)
        {
            return await Task.Run(() =>
            {
                var images = new List<PixelArtImage>();
                
                if (!Directory.Exists(folderPath)) return images;

                try
                {
                    // Scan all PNG files in all subfolders recursively
                    var pngFiles = Directory.GetFiles(folderPath, "*.png", SearchOption.AllDirectories);
                    int total = pngFiles.Length;
                    int current = 0;

                    foreach (var file in pngFiles)
                    {
                        var image = _imageAnalyzer.AnalyzeImage(file);
                        
                        // Get project name from relative path (first subfolder from root)
                        var relativePath = Path.GetRelativePath(folderPath, file);
                        var pathParts = relativePath.Split(Path.DirectorySeparatorChar);
                        
                        if (pathParts.Length > 1)
                        {
                            // Use first subfolder as project name
                            image.ProjectName = pathParts[0];
                        }
                        else
                        {
                            // File is in root folder
                            image.ProjectName = projectName ?? Path.GetFileName(folderPath) ?? "Root";
                        }
                        
                        images.Add(image);

                        current++;
                        progress?.Report((int)((double)current / total * 100));
                    }
                }
                catch
                {
                    // Return partial results
                }

                return images;
            });
        }

        public List<string> GetProjectFolders(string rootFolder)
        {
            var projects = new List<string>();
            
            if (!Directory.Exists(rootFolder)) return projects;

            try
            {
                // Each subfolder is a project
                var folders = Directory.GetDirectories(rootFolder);
                projects.AddRange(folders);
            }
            catch
            {
                // Return empty list
            }

            return projects;
        }
    }
}
