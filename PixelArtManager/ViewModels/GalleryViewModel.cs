using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using PixelArtManager.Commands;
using PixelArtManager.Models;
using PixelArtManager.Services;

namespace PixelArtManager.ViewModels
{
    public class GalleryViewModel : ViewModelBase
    {
        private readonly ProjectService _projectService;
        private readonly ImageAnalyzerService _imageAnalyzer;
        private readonly AsepriteService _asepriteService;
        private readonly FileWatcherService _fileWatcher;
        private readonly ImageCacheService _imageCacheService;

        private string? _selectedProjectFilter;
        private PixelArtImage? _selectedImage;
        private bool _isLoading;
        private int _loadProgress;
        private SizeFilterItem? _selectedSizeFilter;
        private ColorFilterItem? _selectedColorFilter;
        private string _searchText = string.Empty;
        private string? _selectedAssignmentFilter;
        private HashSet<string> _assignedImagePaths = new();
        private List<PixelArtImage> _allFilteredImages = new();
        private int _loadedImageCount = 0;
        private const int ImagesPerBatch = 100;
        private bool _hasMoreImages = false;

        public ObservableCollection<PixelArtImage> Images { get; } = new();
        public ObservableCollection<PixelArtImage> FilteredImages { get; } = new();
        public ObservableCollection<string> ProjectFilters { get; } = new() { "All Projects" };
        
        // Dynamic filter collections
        public ObservableCollection<SizeFilterItem> SizeFilters { get; } = new();
        public ObservableCollection<ColorFilterItem> ColorFilters { get; } = new();
        public ObservableCollection<FilterItem> AssignmentFilters { get; } = new();

        public string? SelectedProjectFilter
        {
            get => _selectedProjectFilter;
            set
            {
                if (SetProperty(ref _selectedProjectFilter, value))
                {
                    ApplyFilter();
                }
            }
        }

        public SizeFilterItem? SelectedSizeFilter
        {
            get => _selectedSizeFilter;
            set
            {
                // Deselect previous
                if (_selectedSizeFilter != null) _selectedSizeFilter.IsSelected = false;
                
                if (SetProperty(ref _selectedSizeFilter, value))
                {
                    if (value != null) value.IsSelected = true;
                    ApplyFilter();
                }
            }
        }

        public ColorFilterItem? SelectedColorFilter
        {
            get => _selectedColorFilter;
            set
            {
                // Deselect previous
                if (_selectedColorFilter != null) _selectedColorFilter.IsSelected = false;
                
                if (SetProperty(ref _selectedColorFilter, value))
                {
                    if (value != null) value.IsSelected = true;
                    ApplyFilter();
                }
            }
        }

        public string? SelectedAssignmentFilter
        {
            get => _selectedAssignmentFilter;
            set
            {
                if (SetProperty(ref _selectedAssignmentFilter, value))
                {
                    ApplyFilter();
                }
            }
        }

        public PixelArtImage? SelectedImage
        {
            get => _selectedImage;
            set => SetProperty(ref _selectedImage, value);
        }

        public bool IsLoading
        {
            get => _isLoading;
            set => SetProperty(ref _isLoading, value);
        }

        public int LoadProgress
        {
            get => _loadProgress;
            set => SetProperty(ref _loadProgress, value);
        }

        private string _currentFolderPath = string.Empty;
        public string CurrentFolderPath
        {
            get => _currentFolderPath;
            set => SetProperty(ref _currentFolderPath, value);
        }

        public string SearchText
        {
            get => _searchText;
            set
            {
                if (SetProperty(ref _searchText, value))
                {
                    ApplyFilter();
                }
            }
        }

        public bool HasMoreImages
        {
            get => _hasMoreImages;
            set => SetProperty(ref _hasMoreImages, value);
        }

        /// <summary>
        /// Update the set of assigned image paths (called from MainViewModel)
        /// </summary>
        public void UpdateAssignedImages(IEnumerable<string> assignedPaths)
        {
            _assignedImagePaths = new HashSet<string>(assignedPaths, StringComparer.OrdinalIgnoreCase);
            // Notify UI to refresh assigned status
            foreach (var image in Images)
            {
                image.IsAssigned = _assignedImagePaths.Contains(image.FilePath);
            }
        }

        public bool IsImageAssigned(string filePath)
        {
            return _assignedImagePaths.Contains(filePath);
        }

        public ICommand RefreshCommand { get; }
        public ICommand OpenInAsepriteCommand { get; }
        public ICommand ShowInExplorerCommand { get; }
        public ICommand BrowseFolderCommand { get; }
        public ICommand SelectSizeFilterCommand { get; }
        public ICommand SelectColorFilterCommand { get; }
        public ICommand SelectAssignmentFilterCommand { get; }
        public ICommand ClearFiltersCommand { get; }
        public ICommand LoadMoreImagesCommand { get; }

        public event EventHandler<PixelArtImage>? ImageDoubleClicked;
        public event EventHandler<PixelArtImage>? ImageSelectedForAssignment;

        public GalleryViewModel(
            ProjectService projectService,
            ImageAnalyzerService imageAnalyzer,
            AsepriteService asepriteService,
            FileWatcherService fileWatcher)
        {
            _projectService = projectService;
            _imageAnalyzer = imageAnalyzer;
            _asepriteService = asepriteService;
            _fileWatcher = fileWatcher;
            _imageCacheService = new ImageCacheService();

            RefreshCommand = new RelayCommand(async () => await RefreshAsync());
            OpenInAsepriteCommand = new RelayCommand(OpenInAseprite, () => SelectedImage != null);
            ShowInExplorerCommand = new RelayCommand(ShowInExplorer, () => SelectedImage != null);
            BrowseFolderCommand = new RelayCommand(BrowseFolder);
            SelectSizeFilterCommand = new RelayCommand<SizeFilterItem>(SelectSizeFilter);
            SelectColorFilterCommand = new RelayCommand<ColorFilterItem>(SelectColorFilter);
            SelectAssignmentFilterCommand = new RelayCommand<FilterItem>(SelectAssignmentFilter);
            ClearFiltersCommand = new RelayCommand(ClearFilters);
            LoadMoreImagesCommand = new RelayCommand(LoadMoreImages, () => HasMoreImages);

            // Initialize assignment filters
            AssignmentFilters.Add(new FilterItem { Value = "All", DisplayText = "All", IsSelected = true });
            AssignmentFilters.Add(new FilterItem { Value = "Assigned", DisplayText = "✓ Assigned" });
            AssignmentFilters.Add(new FilterItem { Value = "Unassigned", DisplayText = "○ Unassigned" });

            _fileWatcher.FileChanged += OnFileChanged;
            _selectedProjectFilter = "All Projects";
            _selectedAssignmentFilter = "All";

            // Don't auto-load here - MainWindow.OnLoaded will call LoadGallery()
        }

        private void SelectSizeFilter(SizeFilterItem? filter)
        {
            SelectedSizeFilter = (SelectedSizeFilter == filter) ? null : filter;
        }

        private void SelectColorFilter(ColorFilterItem? filter)
        {
            SelectedColorFilter = (SelectedColorFilter == filter) ? null : filter;
        }

        private void SelectAssignmentFilter(FilterItem? filter)
        {
            // Deselect all
            foreach (var f in AssignmentFilters)
                f.IsSelected = false;
            
            if (filter != null)
            {
                filter.IsSelected = true;
                SelectedAssignmentFilter = filter.Value;
            }
            else
            {
                SelectedAssignmentFilter = "All";
            }
        }

        private void ClearFilters()
        {
            SelectedSizeFilter = null;
            SelectedColorFilter = null;
            SelectedProjectFilter = "All Projects";
            SelectedAssignmentFilter = "All";
            
            // Reset assignment filter selection
            foreach (var f in AssignmentFilters)
                f.IsSelected = (f.Value == "All");
        }

        /// <summary>
        /// Get the gallery folder path - checks development and production locations
        /// </summary>
        public static string GetDefaultGalleryPath()
        {
            // Find PixelArtGallery folder - try multiple locations
            string? galleryFolder = null;
            
            // 1. Try relative to app directory (for development)
            var appDir = AppDomain.CurrentDomain.BaseDirectory;
            
            // Check if running from bin\Debug\net8.0-windows
            if (appDir.Contains("bin\\Debug") || appDir.Contains("bin\\Release"))
            {
                // Go up to project root: bin\Debug\net8.0-windows -> PixelArtManager
                var projectDir = Path.GetFullPath(Path.Combine(appDir, "..", "..", ".."));
                var devGallery = Path.Combine(projectDir, "PixelArtGallery");
                if (Directory.Exists(devGallery))
                {
                    galleryFolder = devGallery;
                }
            }
            
            // 2. Fallback to app directory
            if (galleryFolder == null)
            {
                galleryFolder = Path.Combine(appDir, "PixelArtGallery");
            }
            
            // Create gallery folder if it doesn't exist
            if (!Directory.Exists(galleryFolder))
            {
                Directory.CreateDirectory(galleryFolder);
            }

            return galleryFolder;
        }

        private async void BrowseFolder()
        {
            var dialog = new Microsoft.Win32.OpenFolderDialog
            {
                Title = "Select Folder Containing Pixel Art Images"
            };

            if (!string.IsNullOrEmpty(CurrentFolderPath) && Directory.Exists(CurrentFolderPath))
            {
                dialog.InitialDirectory = CurrentFolderPath;
            }

            if (dialog.ShowDialog() == true)
            {
                CurrentFolderPath = dialog.FolderName;
                
                // Save to settings
                var settings = AppSettings.Load();
                settings.DefaultProjectFolder = dialog.FolderName;
                settings.Save();

                await LoadFromFolderAsync(dialog.FolderName);
            }
        }

        public async Task LoadFromFolderAsync(string folderPath)
        {
            if (!Directory.Exists(folderPath)) return;

            CurrentFolderPath = folderPath;
            IsLoading = true;
            LoadProgress = 0;

            try
            {
                // Clear existing data
                Images.Clear();
                FilteredImages.Clear();
                ProjectFilters.Clear();
                ProjectFilters.Add("All Projects");
                SizeFilters.Clear();
                ColorFilters.Clear();
                _imageCacheService.Clear();

                // Scan all images recursively from root folder
                var progress = new Progress<int>(p => LoadProgress = p);
                var images = await _projectService.ScanProjectImagesAsync(folderPath, null, progress);
                
                // Collect project names and prepare filter data while scanning
                var projectNames = new HashSet<string>();
                var sizeGroups = new Dictionary<(int, int), int>();
                var colorCounts = new int[8]; // For 8 color ranges
                
                // Process all images once
                foreach (var image in images)
                {
                    if (!string.IsNullOrEmpty(image.ProjectName))
                    {
                        projectNames.Add(image.ProjectName);
                    }
                    
                    // Count for size filter
                    var sizeKey = (image.BaseWidth, image.BaseHeight);
                    sizeGroups.TryGetValue(sizeKey, out var count);
                    sizeGroups[sizeKey] = count + 1;
                    
                    // Count for color filter
                    var colorIndex = GetColorRangeIndex(image.ColorCount);
                    if (colorIndex >= 0) colorCounts[colorIndex]++;
                }
                
                // Batch add to ObservableCollection - single UI update
                foreach (var image in images)
                {
                    Images.Add(image);
                }

                // Add project filters sorted
                foreach (var projectName in projectNames.OrderBy(n => n))
                {
                    ProjectFilters.Add(projectName);
                }

                // Build dynamic filters with pre-computed counts
                BuildDynamicFilters(sizeGroups, colorCounts);
                
                // Defer filter application slightly to let UI settle
                await System.Threading.Tasks.Task.Delay(50);
                ApplyFilter();
                _fileWatcher.StartWatchingFolder(folderPath);

                // Preload thumbnails in background
                _ = Task.Run(async () =>
                {
                    foreach (var img in Images.Take(50)) // Preload first 50 images
                    {
                        await _imageCacheService.LoadImageAsync(img.FilePath);
                    }
                });
            }
            finally
            {
                IsLoading = false;
                LoadProgress = 100;
            }
        }

        private int GetColorRangeIndex(int colorCount)
        {
            if (colorCount <= 4) return 0;
            if (colorCount <= 8) return 1;
            if (colorCount <= 16) return 2;
            if (colorCount <= 32) return 3;
            if (colorCount <= 64) return 4;
            if (colorCount <= 128) return 5;
            if (colorCount <= 256) return 6;
            return 7; // 256+
        }

        private void BuildDynamicFilters(Dictionary<(int, int), int> sizeGroups, int[] colorCounts)
        {
            // Build size filters from pre-computed data
            foreach (var kvp in sizeGroups.OrderBy(x => x.Key.Item1 * x.Key.Item2))
            {
                var (width, height) = kvp.Key;
                SizeFilters.Add(new SizeFilterItem
                {
                    Value = $"{width}x{height}",
                    DisplayText = $"{width}×{height}",
                    Width = width,
                    Height = height,
                    Count = kvp.Value
                });
            }

            // Build color count filters from pre-computed data
            var colorRanges = new[]
            {
                (1, 4, "1-4", 0),
                (5, 8, "5-8", 1),
                (9, 16, "9-16", 2),
                (17, 32, "17-32", 3),
                (33, 64, "33-64", 4),
                (65, 128, "65-128", 5),
                (129, 256, "129-256", 6),
                (257, int.MaxValue, "256+", 7)
            };

            foreach (var (min, max, label, index) in colorRanges)
            {
                var count = colorCounts[index];
                if (count > 0)
                {
                    ColorFilters.Add(new ColorFilterItem
                    {
                        Value = label,
                        DisplayText = $"{label}c",
                        MinColors = min,
                        MaxColors = max,
                        Count = count
                    });
                }
            }
        }

        public async Task RefreshAsync()
        {
            if (!string.IsNullOrEmpty(CurrentFolderPath) && Directory.Exists(CurrentFolderPath))
            {
                await LoadFromFolderAsync(CurrentFolderPath);
            }
            else
            {
                var galleryPath = GetDefaultGalleryPath();
                await LoadFromFolderAsync(galleryPath);
            }
        }

        private void ApplyFilter()
        {
            var filtered = Images.AsEnumerable();

            // Project filter
            if (!string.IsNullOrEmpty(SelectedProjectFilter) && SelectedProjectFilter != "All Projects")
            {
                filtered = filtered.Where(i => i.ProjectName == SelectedProjectFilter);
            }

            // Search by filename
            if (!string.IsNullOrEmpty(SearchText))
            {
                var searchLower = SearchText.ToLower();
                filtered = filtered.Where(i => i.FileName.ToLower().Contains(searchLower));
            }
            
            // Size filter
            if (SelectedSizeFilter != null)
            {
                filtered = filtered.Where(i => i.BaseWidth == SelectedSizeFilter.Width && i.BaseHeight == SelectedSizeFilter.Height);
            }

            // Color filter
            if (SelectedColorFilter != null)
            {
                filtered = filtered.Where(i => i.ColorCount >= SelectedColorFilter.MinColors && i.ColorCount <= SelectedColorFilter.MaxColors);
            }

            // Assignment filter
            if (!string.IsNullOrEmpty(SelectedAssignmentFilter) && SelectedAssignmentFilter != "All")
            {
                if (SelectedAssignmentFilter == "Assigned")
                {
                    filtered = filtered.Where(i => _assignedImagePaths.Contains(i.FilePath));
                }
                else if (SelectedAssignmentFilter == "Unassigned")
                {
                    filtered = filtered.Where(i => !_assignedImagePaths.Contains(i.FilePath));
                }
            }

            // Prepare result list
            _allFilteredImages = filtered.ToList();

            // Update IsAssigned status only if needed
            if (SelectedAssignmentFilter != "Assigned" && SelectedAssignmentFilter != "Unassigned")
            {
                foreach (var img in _allFilteredImages)
                {
                    img.IsAssigned = _assignedImagePaths.Contains(img.FilePath);
                }
            }

            // Reset and load first batch
            _loadedImageCount = 0;
            FilteredImages.Clear();
            LoadNextBatch();
        }

        private void LoadNextBatch()
        {
            var imagesToLoad = _allFilteredImages
                .Skip(_loadedImageCount)
                .Take(ImagesPerBatch)
                .ToList();

            foreach (var img in imagesToLoad)
            {
                FilteredImages.Add(img);
            }

            _loadedImageCount += imagesToLoad.Count;
            HasMoreImages = _loadedImageCount < _allFilteredImages.Count;
        }

        private void LoadMoreImages()
        {
            if (!HasMoreImages) return;
            LoadNextBatch();
        }

        private void OpenInAseprite()
        {
            if (SelectedImage == null) return;

            try
            {
                _asepriteService.OpenFile(SelectedImage.FilePath);
                ImageDoubleClicked?.Invoke(this, SelectedImage);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Failed to open Aseprite: {ex.Message}", "Error",
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
        }

        private void ShowInExplorer()
        {
            if (SelectedImage == null || !File.Exists(SelectedImage.FilePath)) return;

            try
            {
                System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{SelectedImage.FilePath}\"");
            }
            catch
            {
                // Ignore errors
            }
        }

        private void OnFileChanged(object? sender, string filePath)
        {
            // Re-analyze the changed file
            System.Windows.Application.Current?.Dispatcher.Invoke(() =>
            {
                var existingImage = Images.FirstOrDefault(i => i.FilePath == filePath);
                if (existingImage != null)
                {
                    var updatedImage = _imageAnalyzer.AnalyzeImage(filePath);
                    existingImage.Width = updatedImage.Width;
                    existingImage.Height = updatedImage.Height;
                    existingImage.ColorCount = updatedImage.ColorCount;
                    existingImage.ThumbnailData = updatedImage.ThumbnailData;
                    existingImage.LastModified = updatedImage.LastModified;
                }
                else if (Path.GetExtension(filePath).ToLower() == ".png")
                {
                    // New file added
                    var newImage = _imageAnalyzer.AnalyzeImage(filePath);
                    var parentDir = Path.GetDirectoryName(filePath);
                    newImage.ProjectName = Path.GetFileName(parentDir) ?? "Unknown";
                    Images.Add(newImage);
                    ApplyFilter();
                }
            });
        }

        public void OnImageDoubleClick(PixelArtImage image)
        {
            SelectedImage = image;
            OpenInAseprite();
        }

        public void AssignSelectedToLevel()
        {
            if (SelectedImage != null)
            {
                ImageSelectedForAssignment?.Invoke(this, SelectedImage);
            }
        }

        // Get thumbnail size based on image scale
        public int GetThumbnailSize(PixelArtImage image)
        {
            // Base size is 80, scale based on image dimensions
            var minDim = Math.Min(image.Width, image.Height);
            if (minDim <= 16) return 60;
            if (minDim <= 32) return 80;
            if (minDim <= 64) return 100;
            if (minDim <= 128) return 120;
            return 140;
        }
    }
}
