using System;
using System.Collections.ObjectModel;
using System.Windows.Threading;
using PixelArtManager.Models;
using PixelArtManager.Services;

namespace PixelArtManager.ViewModels
{
    public class MonitorViewModel : ViewModelBase, IDisposable
    {
        private readonly ImageAnalyzerService _imageAnalyzer;
        private readonly AsepriteService _asepriteService;
        private readonly FileWatcherService _fileWatcher;
        private readonly DispatcherTimer _refreshTimer;

        private string? _currentFilePath;
        private string _fileName = string.Empty;
        private int _width;
        private int _height;
        private int _uniqueColorCount;
        private bool _isVisible;
        private bool _disposed;

        public string FileName
        {
            get => _fileName;
            set => SetProperty(ref _fileName, value);
        }

        public int Width
        {
            get => _width;
            set 
            { 
                if (SetProperty(ref _width, value))
                {
                    OnPropertyChanged(nameof(Dimensions));
                    OnPropertyChanged(nameof(TotalPixels));
                }
            }
        }

        public int Height
        {
            get => _height;
            set 
            { 
                if (SetProperty(ref _height, value))
                {
                    OnPropertyChanged(nameof(Dimensions));
                    OnPropertyChanged(nameof(TotalPixels));
                }
            }
        }

        public string Dimensions => $"{Width} × {Height}";

        public int TotalPixels => Width * Height;

        public int UniqueColorCount
        {
            get => _uniqueColorCount;
            set => SetProperty(ref _uniqueColorCount, value);
        }

        public bool IsVisible
        {
            get => _isVisible;
            set => SetProperty(ref _isVisible, value);
        }

        public ObservableCollection<ColorInfo> ColorStats { get; } = new();

        public event EventHandler? CloseRequested;

        public MonitorViewModel(
            ImageAnalyzerService imageAnalyzer,
            AsepriteService asepriteService,
            FileWatcherService fileWatcher)
        {
            _imageAnalyzer = imageAnalyzer;
            _asepriteService = asepriteService;
            _fileWatcher = fileWatcher;

            _refreshTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(500)
            };
            _refreshTimer.Tick += OnRefreshTick;

            _fileWatcher.FileChanged += OnFileChanged;
            _asepriteService.AllProcessesClosed += OnAllProcessesClosed;
        }

        public void StartMonitoring(string filePath)
        {
            _currentFilePath = filePath;
            FileName = System.IO.Path.GetFileName(filePath);
            
            UpdateImageInfo();
            
            _fileWatcher.StartWatching(filePath);
            _refreshTimer.Start();
            IsVisible = true;
        }

        public void StopMonitoring()
        {
            _refreshTimer.Stop();
            _fileWatcher.StopWatching();
            IsVisible = false;
            _currentFilePath = null;
        }

        private void OnRefreshTick(object? sender, EventArgs e)
        {
            // Check if Aseprite is still running
            if (!_asepriteService.IsAsepriteRunning())
            {
                StopMonitoring();
                CloseRequested?.Invoke(this, EventArgs.Empty);
                return;
            }

            // Check which file is focused
            var focusedFile = _asepriteService.GetFocusedFilePath();
            if (!string.IsNullOrEmpty(focusedFile) && focusedFile != _currentFilePath)
            {
                _currentFilePath = focusedFile;
                FileName = System.IO.Path.GetFileName(focusedFile);
                _fileWatcher.StartWatching(focusedFile);
                UpdateImageInfo();
            }
        }

        private void OnFileChanged(object? sender, string filePath)
        {
            if (filePath == _currentFilePath)
            {
                System.Windows.Application.Current?.Dispatcher.Invoke(UpdateImageInfo);
            }
        }

        private void OnAllProcessesClosed(object? sender, EventArgs e)
        {
            System.Windows.Application.Current?.Dispatcher.Invoke(() =>
            {
                StopMonitoring();
                CloseRequested?.Invoke(this, EventArgs.Empty);
            });
        }

        private void UpdateImageInfo()
        {
            if (string.IsNullOrEmpty(_currentFilePath)) return;

            try
            {
                var info = _imageAnalyzer.GetImageInfo(_currentFilePath);
                Width = info.width;
                Height = info.height;
                UniqueColorCount = info.colorCount;
                OnPropertyChanged(nameof(Dimensions));

                var colorStats = _imageAnalyzer.GetColorStatistics(_currentFilePath);
                ColorStats.Clear();
                foreach (var stat in colorStats)
                {
                    ColorStats.Add(stat);
                }
            }
            catch
            {
                // Image might be locked, try again later
            }
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                _refreshTimer.Stop();
                _fileWatcher.FileChanged -= OnFileChanged;
                _asepriteService.AllProcessesClosed -= OnAllProcessesClosed;
                _fileWatcher.Dispose();
                _disposed = true;
            }
        }
    }
}
