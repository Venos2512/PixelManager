using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Input;
using Microsoft.Win32;
using PixelArtManager.Commands;
using PixelArtManager.Models;
using PixelArtManager.Services;

namespace PixelArtManager.ViewModels
{
    public class LevelManagerViewModel : ViewModelBase
    {
        private readonly ImageAnalyzerService _imageAnalyzer;
        private readonly CsvService _csvService;
        private readonly AsepriteService _asepriteService;
        private readonly UndoRedoManager _undoRedoManager;
        
        private Level? _selectedLevel;
        private Project? _currentProject;
        private bool _isLoading;
        
        // Pagination
        private const int PageSize = 100;
        private int _currentPage = 1;

        public ObservableCollection<Level> Levels { get; } = new();
        public ObservableCollection<Level> PagedLevels { get; } = new();

        public Level? SelectedLevel
        {
            get => _selectedLevel;
            set => SetProperty(ref _selectedLevel, value);
        }

        public Project? CurrentProject
        {
            get => _currentProject;
            set
            {
                if (SetProperty(ref _currentProject, value))
                {
                    LoadProjectLevels();
                }
            }
        }

        public bool IsLoading
        {
            get => _isLoading;
            set => SetProperty(ref _isLoading, value);
        }

        // Pagination properties
        public int CurrentPage
        {
            get => _currentPage;
            set
            {
                if (SetProperty(ref _currentPage, value))
                {
                    UpdatePagedLevels();
                    OnPropertyChanged(nameof(PageInfo));
                }
            }
        }

        public int TotalPages => Math.Max(1, (int)Math.Ceiling((double)Levels.Count / PageSize));
        
        public string PageInfo => $"Trang {CurrentPage}/{TotalPages} ({Levels.Count} levels)";
        
        public bool CanGoToPreviousPage => CurrentPage > 1;
        public bool CanGoToNextPage => CurrentPage < TotalPages;

        public UndoRedoManager UndoRedoManager => _undoRedoManager;

        // Commands
        public ICommand AddLevelCommand { get; }
        public ICommand RemoveLevelCommand { get; }
        public ICommand ImportCsvCommand { get; }
        public ICommand ExportCsvCommand { get; }
        public ICommand AssignImageCommand { get; }
        public ICommand RemoveImageCommand { get; }
        public ICommand OpenInAsepriteCommand { get; }
        public ICommand UndoCommand { get; }
        public ICommand RedoCommand { get; }
        public ICommand AutoAssignCommand { get; }
        public ICommand NextPageCommand { get; }
        public ICommand PreviousPageCommand { get; }
        public ICommand FirstPageCommand { get; }
        public ICommand LastPageCommand { get; }
        public ICommand RenameAssignedImagesCommand { get; }

        // Event to request opening assign dialog (handled by MainViewModel)
        public event EventHandler<Level>? AssignImageRequested;
        
        // Event to request auto-assign (handled by MainViewModel which has access to Gallery)
        public event EventHandler? AutoAssignRequested;
        
        // Event to notify when bulk level changes are complete
        public event EventHandler? LevelsImported;
        
        // Event to notify when images have been renamed
        public event EventHandler? ImagesRenamed;
        
        public bool IsBulkUpdating { get; private set; }

        public LevelManagerViewModel(
            ImageAnalyzerService imageAnalyzer,
            CsvService csvService,
            AsepriteService asepriteService,
            UndoRedoManager undoRedoManager)
        {
            _imageAnalyzer = imageAnalyzer;
            _csvService = csvService;
            _asepriteService = asepriteService;
            _undoRedoManager = undoRedoManager;

            AddLevelCommand = new RelayCommand(AddLevel);
            RemoveLevelCommand = new RelayCommand(RemoveLevel, () => SelectedLevel != null);
            ImportCsvCommand = new RelayCommand(ImportCsv);
            ExportCsvCommand = new RelayCommand(ExportCsv, () => Levels.Count > 0);
            AssignImageCommand = new RelayCommand(AssignImage);
            RemoveImageCommand = new RelayCommand(RemoveImage);
            OpenInAsepriteCommand = new RelayCommand(OpenInAseprite);
            UndoCommand = new RelayCommand(() => _undoRedoManager.Undo(), () => _undoRedoManager.CanUndo);
            RedoCommand = new RelayCommand(() => _undoRedoManager.Redo(), () => _undoRedoManager.CanRedo);
            AutoAssignCommand = new RelayCommand(() => AutoAssignRequested?.Invoke(this, EventArgs.Empty), () => Levels.Count > 0);
            
            // Pagination commands
            NextPageCommand = new RelayCommand(GoToNextPage, () => CanGoToNextPage);
            PreviousPageCommand = new RelayCommand(GoToPreviousPage, () => CanGoToPreviousPage);
            FirstPageCommand = new RelayCommand(() => CurrentPage = 1, () => CanGoToPreviousPage);
            LastPageCommand = new RelayCommand(() => CurrentPage = TotalPages, () => CanGoToNextPage);
            RenameAssignedImagesCommand = new RelayCommand(RenameAssignedImages, () => Levels.Any(l => !string.IsNullOrEmpty(l.AssignedImagePath)));
            
            // Subscribe to level changes for pagination update
            Levels.CollectionChanged += (s, e) =>
            {
                OnPropertyChanged(nameof(TotalPages));
                OnPropertyChanged(nameof(PageInfo));
                OnPropertyChanged(nameof(CanGoToPreviousPage));
                OnPropertyChanged(nameof(CanGoToNextPage));
                UpdatePagedLevels();
            };
        }

        private void GoToNextPage()
        {
            if (CanGoToNextPage) CurrentPage++;
        }

        private void GoToPreviousPage()
        {
            if (CanGoToPreviousPage) CurrentPage--;
        }

        private void UpdatePagedLevels()
        {
            PagedLevels.Clear();
            var items = Levels.Skip((CurrentPage - 1) * PageSize).Take(PageSize);
            foreach (var item in items)
            {
                PagedLevels.Add(item);
            }
        }

        private void LoadProjectLevels()
        {
            Levels.Clear();
            if (CurrentProject != null)
            {
                foreach (var level in CurrentProject.Levels)
                {
                    Levels.Add(level);
                }
            }
            _currentPage = 1;
            UpdatePagedLevels();
        }

        /// <summary>
        /// Sync all levels back to CurrentProject for saving
        /// </summary>
        public void SyncLevelsToProject()
        {
            if (CurrentProject == null) return;
            
            CurrentProject.Levels.Clear();
            foreach (var level in Levels)
            {
                CurrentProject.Levels.Add(level);
            }
        }

        private void AddLevel()
        {
            var newLevel = new Level
            {
                LevelNumber = Levels.Count + 1,
                Difficulty = Difficulty.Easy,
                Size = "20x20"
            };

            var command = new AddLevelCommand(Levels, newLevel);
            _undoRedoManager.ExecuteCommand(command);
            
            SyncLevelsToProject();
        }

        private void RemoveLevel()
        {
            if (SelectedLevel == null) return;

            var command = new RemoveLevelCommand(Levels, SelectedLevel);
            _undoRedoManager.ExecuteCommand(command);
            
            SyncLevelsToProject();
            
            SelectedLevel = null;
        }

        private void ImportCsv()
        {
            var dialog = new OpenFileDialog
            {
                Filter = "CSV Files (*.csv)|*.csv|All Files (*.*)|*.*",
                Title = "Import Levels from CSV"
            };

            if (dialog.ShowDialog() == true)
            {
                try
                {
                    IsLoading = true;
                    IsBulkUpdating = true;
                    
                    var settings = AppSettings.Load();
                    var importedLevels = _csvService.ImportFromCsv(dialog.FileName, settings.CsvMapping);
                    
                    Levels.Clear();
                    foreach (var level in importedLevels)
                    {
                        Levels.Add(level);
                    }

                    SyncLevelsToProject();

                    _undoRedoManager.Clear();
                    
                    // Reset pagination
                    CurrentPage = 1;
                    UpdatePagedLevels();
                }
                catch (Exception ex)
                {
                    System.Windows.MessageBox.Show($"Failed to import CSV: {ex.Message}", "Error", 
                        System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
                }
                finally
                {
                    IsBulkUpdating = false;
                    IsLoading = false;
                    LevelsImported?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        private void ExportCsv()
        {
            var dialog = new SaveFileDialog
            {
                Filter = "CSV Files (*.csv)|*.csv",
                Title = "Export Levels to CSV",
                FileName = "levels.csv"
            };

            if (dialog.ShowDialog() == true)
            {
                try
                {
                    _csvService.ExportToCsv(dialog.FileName, Levels);
                    System.Windows.MessageBox.Show("Exported successfully!", "Success", 
                        System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    System.Windows.MessageBox.Show($"Failed to export CSV: {ex.Message}", "Error", 
                        System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
                }
            }
        }

        private void AssignImage(object? parameter)
        {
            if (parameter is not Level level) return;

            // Raise event to request opening assign dialog
            AssignImageRequested?.Invoke(this, level);
        }

        /// <summary>
        /// Called from MainViewModel after user selects image from dialog
        /// </summary>
        public void DoAssignImage(Level level, PixelArtImage image)
        {
            try
            {
                var thumbnail = _imageAnalyzer.GenerateThumbnail(image.FilePath, 100, 100);
                var command = new AssignImageCommand(level, image.FilePath, thumbnail);
                _undoRedoManager.ExecuteCommand(command);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Lỗi khi assign: {ex.Message}", "Error",
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
        }

        private void RemoveImage(object? parameter)
        {
            if (parameter is not Level level) return;

            var command = new AssignImageCommand(level, null, null);
            _undoRedoManager.ExecuteCommand(command);
        }

        private void OpenInAseprite(object? parameter)
        {
            if (parameter is not Level level || string.IsNullOrEmpty(level.AssignedImagePath)) return;

            try
            {
                _asepriteService.OpenFile(level.AssignedImagePath);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Failed to open Aseprite: {ex.Message}", "Error",
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
        }

        public void HandleFileDrop(string[] files)
        {
            foreach (var file in files)
            {
                if (Path.GetExtension(file).ToLower() == ".png")
                {
                    var newLevel = new Level
                    {
                        LevelNumber = Levels.Count + 1,
                        Difficulty = Difficulty.Easy
                    };

                    var thumbnail = _imageAnalyzer.GenerateThumbnail(file, 100, 100);
                    var info = _imageAnalyzer.GetImageInfo(file);

                    newLevel.AssignedImagePath = file;
                    newLevel.ThumbnailData = thumbnail;
                    newLevel.Colors = info.colorCount.ToString();
                    newLevel.Size = $"{info.width}x{info.height}";

                    var command = new AddLevelCommand(Levels, newLevel);
                    _undoRedoManager.ExecuteCommand(command);

                    SyncLevelsToProject();
                }
                else if (Path.GetExtension(file).ToLower() == ".csv")
                {
                    // Import CSV directly
                    try
                    {
                        IsBulkUpdating = true;
                        var settings = AppSettings.Load();
                        var importedLevels = _csvService.ImportFromCsv(file, settings.CsvMapping);
                        
                        foreach (var level in importedLevels)
                        {
                            Levels.Add(level);
                        }
                        SyncLevelsToProject();
                    }
                    catch
                    {
                        // Ignore invalid CSVs
                    }
                    finally
                    {
                        IsBulkUpdating = false;
                        LevelsImported?.Invoke(this, EventArgs.Empty);
                    }
                }
            }
        }

        public void HandleImageDrop(PixelArtImage image)
        {
            // Must have a selected level to assign
            if (SelectedLevel == null)
            {
                System.Windows.MessageBox.Show(
                    "Vui lòng chọn một level trước khi assign ảnh.",
                    "Chưa chọn Level",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Warning);
                return;
            }

            // Validate color count: image colors must match level requirement (supports range)
            if (!SelectedLevel.MatchesColorCount(image.ColorCount))
            {
                System.Windows.MessageBox.Show(
                    $"Số màu không khớp!\n\n" +
                    $"Level yêu cầu: {SelectedLevel.Colors} màu\n" +
                    $"Ảnh có: {image.ColorCount} màu",
                    "Không thể Assign",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Warning);
                return;
            }

            // Validate size: image base dimensions must match one of level's allowed sizes
            if (!SelectedLevel.MatchesSize(image.BaseDimensions))
            {
                System.Windows.MessageBox.Show(
                    $"Kích thước không khớp!\n\n" +
                    $"Level yêu cầu: {SelectedLevel.Size}\n" +
                    $"Ảnh có: {image.BaseDimensions}",
                    "Không thể Assign",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Warning);
                return;
            }

            // All validations passed - assign image to level
            var thumbnail = _imageAnalyzer.GenerateThumbnail(image.FilePath, 100, 100);
            var command = new AssignImageCommand(SelectedLevel, image.FilePath, thumbnail);
            _undoRedoManager.ExecuteCommand(command);
            
            SyncLevelsToProject();
        }

        /// <summary>
        /// Auto-assign images to levels based on filename pattern
        /// Called by MainViewModel which has access to Gallery images
        /// </summary>
        public int AutoAssignImages(IEnumerable<PixelArtImage> galleryImages, string pattern)
        {
            int assignedCount = 0;
            
            try
            {
                var regex = new Regex(pattern, RegexOptions.IgnoreCase);
                
                foreach (var image in galleryImages)
                {
                    // Extract level number from filename
                    var match = regex.Match(image.FileName);
                    if (match.Success && match.Groups.Count > 1)
                    {
                        if (int.TryParse(match.Groups[1].Value, out int levelNumber))
                        {
                            // Find matching level - ONLY check level number, ignore size/color
                            var level = Levels.FirstOrDefault(l => l.LevelNumber == levelNumber);
                            if (level != null)
                            {
                                // Auto-assign is POWERFUL - assign even if already has image
                                var thumbnail = _imageAnalyzer.GenerateThumbnail(image.FilePath, 100, 100);
                                var command = new AssignImageCommand(level, image.FilePath, thumbnail);
                                _undoRedoManager.ExecuteCommand(command);
                                
                                // Also update level's size and colors from the image
                                level.Size = image.BaseDimensions;
                                level.Colors = image.ColorCount.ToString();
                                
                                assignedCount++;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(
                    $"Lỗi regex pattern: {ex.Message}",
                    "Auto-Assign Error",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Error);
            }
            
            return assignedCount;
        }

        /// <summary>
        /// Rename all assigned images to match Paint_Lv{number} pattern
        /// </summary>
        private void RenameAssignedImages()
        {
            var levelsWithImages = Levels.Where(l => !string.IsNullOrEmpty(l.AssignedImagePath)).ToList();
            
            if (levelsWithImages.Count == 0)
            {
                System.Windows.MessageBox.Show(
                    "Không có ảnh nào đã được assign.",
                    "Không có ảnh",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Information);
                return;
            }

            // Preview what will be renamed
            var preview = new System.Text.StringBuilder();
            preview.AppendLine($"Sẽ đổi tén {levelsWithImages.Count} ảnh:\n");
            
            var renames = new List<(Level level, string oldPath, string newPath)>();
            
            foreach (var level in levelsWithImages)
            {
                var oldPath = level.AssignedImagePath!;
                var directory = Path.GetDirectoryName(oldPath);
                var extension = Path.GetExtension(oldPath);
                var newFileName = $"Paint_Lv{level.LevelNumber}{extension}";
                var newPath = Path.Combine(directory!, newFileName);
                
                // Skip if already has correct name
                if (Path.GetFileName(oldPath).Equals(newFileName, StringComparison.OrdinalIgnoreCase))
                    continue;
                    
                renames.Add((level, oldPath, newPath));
                preview.AppendLine($"Level {level.LevelNumber}: {Path.GetFileName(oldPath)} → {newFileName}");
            }

            if (renames.Count == 0)
            {
                System.Windows.MessageBox.Show(
                    "Tất cả các ảnh đã có tén đúng theo cú pháp Paint_Lv{number}.",
                    "Không cần đổi tén",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Information);
                return;
            }

            // Show confirmation
            var result = System.Windows.MessageBox.Show(
                preview.ToString() + "\nĐổi tén các file này?",
                "Xác nhận đổi tén",
                System.Windows.MessageBoxButton.YesNo,
                System.Windows.MessageBoxImage.Question);

            if (result != System.Windows.MessageBoxResult.Yes)
                return;

            // Perform renames
            int successCount = 0;
            int failCount = 0;
            var errors = new System.Text.StringBuilder();

            foreach (var (level, oldPath, newPath) in renames)
            {
                try
                {
                    // Check if target file already exists
                    if (File.Exists(newPath))
                    {
                        errors.AppendLine($"Level {level.LevelNumber}: File {Path.GetFileName(newPath)} đã tồn tại");
                        failCount++;
                        continue;
                    }

                    // Rename file
                    File.Move(oldPath, newPath);
                    
                    // Update level's assigned path
                    level.AssignedImagePath = newPath;
                    
                    // Update thumbnail if needed
                    var thumbnail = _imageAnalyzer.GenerateThumbnail(newPath, 100, 100);
                    level.ThumbnailData = thumbnail;
                    
                    successCount++;
                }
                catch (Exception ex)
                {
                    errors.AppendLine($"Level {level.LevelNumber}: {ex.Message}");
                    failCount++;
                }
            }

            // Sync to project and save
            SyncLevelsToProject();
            
            // Notify MainViewModel to refresh gallery
            ImagesRenamed?.Invoke(this, EventArgs.Empty);

            // Show results
            var message = $"Đã đổi tén thành công: {successCount} ảnh";
            if (failCount > 0)
            {
                message += $"\nThất bại: {failCount} ảnh\n\nLỗi:\n{errors}";
            }

            System.Windows.MessageBox.Show(
                message,
                "Đổi tén hoàn tất",
                System.Windows.MessageBoxButton.OK,
                failCount > 0 ? System.Windows.MessageBoxImage.Warning : System.Windows.MessageBoxImage.Information);
        }
    }
}
