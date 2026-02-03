using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows.Input;
using Microsoft.Win32;
using PixelArtManager.Commands;
using PixelArtManager.Models;
using PixelArtManager.Services;
using PixelArtManager.Views;

namespace PixelArtManager.ViewModels
{
    public class MainViewModel : ViewModelBase
    {
        private readonly ProjectService _projectService;
        private readonly ImageAnalyzerService _imageAnalyzer;
        private readonly CsvService _csvService;
        private readonly AsepriteService _asepriteService;
        private readonly FileWatcherService _fileWatcher;
        private readonly UndoRedoManager _undoRedoManager;

        private Project? _currentProject;
        private int _selectedTabIndex;
        private string _statusMessage = "Ready";

        public ObservableCollection<Project> Projects { get; } = new();

        public Project? CurrentProject
        {
            get => _currentProject;
            set
            {
                if (SetProperty(ref _currentProject, value))
                {
                    LevelManagerViewModel.CurrentProject = value;
                    
                    // Update gallery assigned status and matching counts when project changes
                    UpdateGalleryAssignedStatus();
                    UpdateMatchingImageCounts();
                    
                    OnPropertyChanged(nameof(WindowTitle));
                }
            }
        }

        public int SelectedTabIndex
        {
            get => _selectedTabIndex;
            set => SetProperty(ref _selectedTabIndex, value);
        }

        public string StatusMessage
        {
            get => _statusMessage;
            set => SetProperty(ref _statusMessage, value);
        }

        public string WindowTitle => CurrentProject != null 
            ? $"Pixel Art Manager - {CurrentProject.Name}"
            : "Pixel Art Manager";

        public LevelManagerViewModel LevelManagerViewModel { get; }
        public GalleryViewModel GalleryViewModel { get; }
        public UndoRedoManager UndoRedoManager => _undoRedoManager;

        // Commands
        public ICommand NewProjectCommand { get; }
        public ICommand OpenProjectCommand { get; }
        public ICommand SaveProjectCommand { get; }
        public ICommand OpenSettingsCommand { get; }
        public ICommand ExitCommand { get; }

        public event EventHandler? SettingsRequested;
        public event EventHandler<string>? MonitorRequested;

        public MainViewModel()
        {
            _imageAnalyzer = new ImageAnalyzerService();
            _projectService = new ProjectService(_imageAnalyzer);
            _csvService = new CsvService(_imageAnalyzer);
            _undoRedoManager = new UndoRedoManager();
            
            var settings = AppSettings.Load();
            _asepriteService = new AsepriteService(settings);
            _fileWatcher = new FileWatcherService();

            LevelManagerViewModel = new LevelManagerViewModel(
                _imageAnalyzer, _csvService, _asepriteService, _undoRedoManager);

            GalleryViewModel = new GalleryViewModel(
                _projectService, _imageAnalyzer, _asepriteService, _fileWatcher);

            GalleryViewModel.ImageDoubleClicked += OnImageDoubleClicked;
            GalleryViewModel.ImageSelectedForAssignment += OnImageSelectedForAssignment;
            LevelManagerViewModel.AssignImageRequested += OnAssignImageRequested;
            LevelManagerViewModel.AutoAssignRequested += OnAutoAssignRequested;
            
            // Subscribe to level changes to update assigned status and matching counts
            LevelManagerViewModel.Levels.CollectionChanged += (s, e) => 
            {
                if (LevelManagerViewModel.IsBulkUpdating) return;
                UpdateGalleryAssignedStatus();
                UpdateMatchingImageCounts();
                
                // Auto-save when levels collection changes (add/remove)
                if (CurrentProject != null && e.Action != System.Collections.Specialized.NotifyCollectionChangedAction.Move)
                {
                    try
                    {
                        LevelManagerViewModel.SyncLevelsToProject();
                        _projectService.SaveProject(CurrentProject);
                    }
                    catch
                    {
                        // Silently fail - user can manually save
                    }
                }
            };
            
            // Subscribe to bulk update completion
            LevelManagerViewModel.LevelsImported += (s, e) =>
            {
                UpdateGalleryAssignedStatus();
                UpdateMatchingImageCounts();
                
                // Auto-save project after importing levels
                if (CurrentProject != null)
                {
                    try
                    {
                        LevelManagerViewModel.SyncLevelsToProject();
                        _projectService.SaveProject(CurrentProject);
                        StatusMessage = $"✓ Imported and saved {LevelManagerViewModel.Levels.Count} levels";
                    }
                    catch (Exception ex)
                    {
                        StatusMessage = $"Imported but failed to save: {ex.Message}";
                    }
                }
            };
            
            // Subscribe to image rename completion
            LevelManagerViewModel.ImagesRenamed += async (s, e) =>
            {
                // Reload gallery to refresh thumbnails and filenames
                if (CurrentProject != null)
                {
                    await GalleryViewModel.LoadFromFolderAsync(CurrentProject.FolderPath);
                    UpdateGalleryAssignedStatus();
                    StatusMessage = "✓ Gallery refreshed after rename";
                }
            };

            NewProjectCommand = new RelayCommand(NewProject);
            OpenProjectCommand = new RelayCommand(OpenProject);
            SaveProjectCommand = new RelayCommand(SaveProject, () => CurrentProject != null);
            OpenSettingsCommand = new RelayCommand(OpenSettings);
            ExitCommand = new RelayCommand(() => System.Windows.Application.Current.Shutdown());

            LoadRecentProjects();
        }

        private void OnImageSelectedForAssignment(object? sender, PixelArtImage image)
        {
            // Assign image to selected level in Level Manager
            var selectedLevel = LevelManagerViewModel.SelectedLevel;
            if (selectedLevel == null)
            {
                StatusMessage = "Vui lòng chọn một level trước khi assign ảnh";
                System.Windows.MessageBox.Show(
                    "Vui lòng chọn một level trước khi assign ảnh.",
                    "Chưa chọn Level",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Warning);
                return;
            }

            // Validate color count (supports range like "5-7")
            if (!selectedLevel.MatchesColorCount(image.ColorCount))
            {
                StatusMessage = $"Số màu không khớp: Level yêu cầu {selectedLevel.Colors}, ảnh có {image.ColorCount}";
                System.Windows.MessageBox.Show(
                    $"Số màu không khớp!\n\n" +
                    $"Level yêu cầu: {selectedLevel.Colors} màu\n" +
                    $"Ảnh có: {image.ColorCount} màu",
                    "Không thể Assign",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Warning);
                return;
            }

            // Validate size (base dimensions)
            if (image.BaseDimensions != selectedLevel.Size)
            {
                StatusMessage = $"Kích thước không khớp: Level yêu cầu {selectedLevel.Size}, ảnh có {image.BaseDimensions}";
                System.Windows.MessageBox.Show(
                    $"Kích thước không khớp!\n\n" +
                    $"Level yêu cầu: {selectedLevel.Size}\n" +
                    $"Ảnh có: {image.BaseDimensions}",
                    "Không thể Assign",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Warning);
                return;
            }

            // All validations passed - assign image
            try
            {
                var thumbnail = _imageAnalyzer.GenerateThumbnail(image.FilePath, 100, 100);
                var command = new AssignImageCommand(selectedLevel, image.FilePath, thumbnail);
                _undoRedoManager.ExecuteCommand(command);
                
                StatusMessage = $"✓ Đã assign {image.FileName} vào Level {selectedLevel.LevelNumber}";
                UpdateGalleryAssignedStatus();
                UpdateMatchingImageCounts();
                
                // Auto-save project after assignment
                if (CurrentProject != null)
                {
                    LevelManagerViewModel.SyncLevelsToProject();
                    _projectService.SaveProject(CurrentProject);
                }
            }
            catch (Exception ex)
            {
                StatusMessage = $"Lỗi khi assign: {ex.Message}";
            }
        }

        private void OnAssignImageRequested(object? sender, Level level)
        {
            // Get all assigned image paths to filter out
            var assignedPaths = LevelManagerViewModel.Levels
                .Where(l => !string.IsNullOrEmpty(l.AssignedImagePath))
                .Select(l => l.AssignedImagePath!)
                .ToList();

            // Create dialog ViewModel
            var dialogViewModel = new AssignImageDialogViewModel(
                level, 
                GalleryViewModel.Images, 
                assignedPaths);

            // Create and show dialog
            var dialog = new AssignImageDialog
            {
                DataContext = dialogViewModel,
                Owner = System.Windows.Application.Current.MainWindow
            };

            // Handle assign event
            dialogViewModel.ImageAssigned += (s, image) =>
            {
                dialog.SetResult(image);
            };

            if (dialog.ShowDialog() == true && dialog.SelectedImage != null)
            {
                LevelManagerViewModel.DoAssignImage(level, dialog.SelectedImage);
                StatusMessage = $"✓ Đã assign {dialog.SelectedImage.FileName} vào Level {level.LevelNumber}";
                
                // Auto-save project after assignment
                if (CurrentProject != null)
                {
                    LevelManagerViewModel.SyncLevelsToProject();
                    _projectService.SaveProject(CurrentProject);
                }
            }
        }

        private void OnAutoAssignRequested(object? sender, EventArgs e)
        {
            var settings = AppSettings.Load();
            var pattern = settings.CsvMapping.AutoAssignPattern;
            
            // Validate regex pattern
            if (!string.IsNullOrEmpty(pattern))
            {
                try
                {
                    _ = new System.Text.RegularExpressions.Regex(pattern);
                }
                catch (Exception ex)
                {
                    System.Windows.MessageBox.Show(
                        $"Lỗi regex pattern: {ex.Message}\n\n" +
                        $"Pattern hiện tại: {pattern}\n\n" +
                        "Vui lòng vào Settings để sửa lại pattern.",
                        "Invalid Pattern",
                        System.Windows.MessageBoxButton.OK,
                        System.Windows.MessageBoxImage.Error);
                    return;
                }
            }
            
            if (string.IsNullOrEmpty(pattern))
            {
                System.Windows.MessageBox.Show(
                    "Chưa cấu hình Auto-Assign Pattern.\nVào Settings để cấu hình regex pattern.",
                    "Thiếu Pattern",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Warning);
                return;
            }

            var assignedCount = LevelManagerViewModel.AutoAssignImages(GalleryViewModel.Images, pattern);
            
            if (assignedCount > 0)
            {
                StatusMessage = $"✓ Auto-assign thành công: {assignedCount} ảnh đã được gán vào level tương ứng";
                UpdateGalleryAssignedStatus();
                UpdateMatchingImageCounts();
                
                // Auto-save project after auto-assign
                if (CurrentProject != null)
                {
                    LevelManagerViewModel.SyncLevelsToProject();
                    _projectService.SaveProject(CurrentProject);
                }
                
                System.Windows.MessageBox.Show(
                    $"Đã tự động gán {assignedCount} ảnh vào các level tương ứng.",
                    "Auto-Assign Hoàn Tất",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Information);
            }
            else
            {
                StatusMessage = "Auto-assign: Không tìm thấy ảnh phù hợp";
                System.Windows.MessageBox.Show(
                    "Không tìm thấy ảnh nào phù hợp để gán.\n\n" +
                    "Kiểm tra:\n" +
                    "• Filename pattern trong Settings\n" +
                    "• Level number trong danh sách Level Manager",
                    "Không Có Kết Quả",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Information);
            }
        }

        /// <summary>
        /// Update assigned status for all images in gallery based on current levels
        /// </summary>
        private void UpdateGalleryAssignedStatus()
        {
            var assignedPaths = LevelManagerViewModel.Levels
                .Where(l => !string.IsNullOrEmpty(l.AssignedImagePath))
                .Select(l => l.AssignedImagePath!)
                .ToList();
            
            GalleryViewModel.UpdateAssignedImages(assignedPaths);
        }

        /// <summary>
        /// Update matching image count for all levels based on gallery images
        /// </summary>
        public void UpdateMatchingImageCounts()
        {
            var images = GalleryViewModel.Images.ToList();
            var assignedPaths = LevelManagerViewModel.Levels
                .Where(l => !string.IsNullOrEmpty(l.AssignedImagePath))
                .Select(l => l.AssignedImagePath!)
                .ToHashSet();

            foreach (var level in LevelManagerViewModel.Levels)
            {
                // Count images that match this level's requirements (size and color range)
                // Size can be multiple values like "25x25;25x30" - image matches if it fits ANY size
                var count = images.Count(img => 
                    level.MatchesColorCount(img.ColorCount) && 
                    level.MatchesSize(img.BaseDimensions) &&
                    !assignedPaths.Contains(img.FilePath));
                
                level.MatchingImageCount = count;
            }
        }

        private void LoadRecentProjects()
        {
            var settings = AppSettings.Load();
            foreach (var path in settings.RecentProjects)
            {
                if (Directory.Exists(path))
                {
                    var project = _projectService.LoadProject(path);
                    if (project != null)
                    {
                        Projects.Add(project);
                    }
                }
            }
        }

        private void NewProject()
        {
            var dialog = new OpenFolderDialog
            {
                Title = "Select Folder for New Project"
            };

            if (dialog.ShowDialog() == true)
            {
                var folderName = Path.GetFileName(dialog.FolderName);
                var project = _projectService.CreateProject(dialog.FolderName, folderName ?? "New Project");
                
                Projects.Add(project);
                CurrentProject = project;
                
                AddToRecentProjects(dialog.FolderName);
                StatusMessage = $"Created project: {project.Name}";
            }
        }

        private void OpenProject()
        {
            var dialog = new OpenFolderDialog
            {
                Title = "Select Project Folder"
            };

            if (dialog.ShowDialog() == true)
            {
                var project = _projectService.LoadProject(dialog.FolderName);
                if (project != null)
                {
                    if (!Projects.Contains(project))
                    {
                        Projects.Add(project);
                    }
                    CurrentProject = project;
                    
                    AddToRecentProjects(dialog.FolderName);
                    StatusMessage = $"Opened project: {project.Name}";
                }
            }
        }

        private void SaveProject()
        {
            if (CurrentProject == null) return;

            try
            {
                // Sync levels from LevelManagerViewModel to Project
                LevelManagerViewModel.SyncLevelsToProject();
                
                _projectService.SaveProject(CurrentProject);
                StatusMessage = $"Saved project: {CurrentProject.Name}";
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Failed to save project: {ex.Message}", "Error",
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
        }

        private void DeleteProject()
        {
            if (CurrentProject == null) return;

            var result = System.Windows.MessageBox.Show(
                $"Bạn có chắc muốn xóa dữ liệu của project '{CurrentProject.Name}'?\n\n" +
                "Lưu ý: Chỉ xóa file project.json, không xóa các file ảnh.",
                "Xóa Project Data",
                System.Windows.MessageBoxButton.YesNo,
                System.Windows.MessageBoxImage.Warning);

            if (result == System.Windows.MessageBoxResult.Yes)
            {
                try
                {
                    _projectService.DeleteProject(CurrentProject);
                    
                    // Clear current project and levels
                    var projectName = CurrentProject.Name;
                    CurrentProject = null;
                    LevelManagerViewModel.Levels.Clear();
                    
                    StatusMessage = $"\u2713 Đã xóa project data: {projectName}";
                    
                    System.Windows.MessageBox.Show(
                        $"Đã xóa dữ liệu của project '{projectName}' thành công.",
                        "Thành công",
                        System.Windows.MessageBoxButton.OK,
                        System.Windows.MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    System.Windows.MessageBox.Show(
                        $"Lỗi khi xóa project: {ex.Message}",
                        "Lỗi",
                        System.Windows.MessageBoxButton.OK,
                        System.Windows.MessageBoxImage.Error);
                }
            }
        }

        private void OpenSettings()
        {
            SettingsRequested?.Invoke(this, EventArgs.Empty);
        }

        private void OnImageDoubleClicked(object? sender, PixelArtImage image)
        {
            MonitorRequested?.Invoke(this, image.FilePath);
        }

        private void AddToRecentProjects(string path)
        {
            var settings = AppSettings.Load();
            settings.RecentProjects.Remove(path);
            settings.RecentProjects.Insert(0, path);
            
            if (settings.RecentProjects.Count > 10)
            {
                settings.RecentProjects.RemoveRange(10, settings.RecentProjects.Count - 10);
            }
            
            settings.Save();
        }

        public async void LoadGallery()
        {
            // Use the default gallery path (PixelArtGallery folder)
            var galleryPath = GalleryViewModel.GetDefaultGalleryPath();
            await GalleryViewModel.LoadFromFolderAsync(galleryPath);
        }
    }
}
