using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace PixelArtManager.Models
{
    public class PixelArtImage : INotifyPropertyChanged
    {
        private string _filePath = string.Empty;
        private string _fileName = string.Empty;
        private string _projectName = string.Empty;
        private int _width;
        private int _height;
        private int _colorCount;
        private DateTime _lastModified;
        private byte[]? _thumbnailData;
        private int _scaleFactor = 1;
        private bool _isAssigned;

        public string FilePath
        {
            get => _filePath;
            set 
            { 
                _filePath = value; 
                OnPropertyChanged();
                FileName = System.IO.Path.GetFileName(value);
            }
        }

        public string FileName
        {
            get => _fileName;
            set { _fileName = value; OnPropertyChanged(); }
        }

        public string ProjectName
        {
            get => _projectName;
            set { _projectName = value; OnPropertyChanged(); }
        }

        public int Width
        {
            get => _width;
            set 
            { 
                _width = value; 
                OnPropertyChanged(); 
                UpdateScaleFactor();
            }
        }

        public int Height
        {
            get => _height;
            set 
            { 
                _height = value; 
                OnPropertyChanged();
                UpdateScaleFactor();
            }
        }

        /// <summary>
        /// Scale factor detected from image dimensions (1x, 2x, 3x, etc.)
        /// </summary>
        public int ScaleFactor
        {
            get => _scaleFactor;
            set 
            { 
                _scaleFactor = value; 
                OnPropertyChanged(); 
                OnPropertyChanged(nameof(BaseWidth));
                OnPropertyChanged(nameof(BaseHeight));
                OnPropertyChanged(nameof(BaseDimensions));
                OnPropertyChanged(nameof(Dimensions));
                OnPropertyChanged(nameof(ScaleLabel));
            }
        }

        /// <summary>
        /// Base width after downscaling
        /// </summary>
        public int BaseWidth => _scaleFactor > 0 ? _width / _scaleFactor : _width;

        /// <summary>
        /// Base height after downscaling
        /// </summary>
        public int BaseHeight => _scaleFactor > 0 ? _height / _scaleFactor : _height;

        /// <summary>
        /// Display string: base dimensions with scale factor
        /// </summary>
        public string Dimensions => _scaleFactor > 1 
            ? $"{BaseWidth}x{BaseHeight} ({_scaleFactor}x)" 
            : $"{BaseWidth}x{BaseHeight}";

        /// <summary>
        /// Base dimensions only (after downscale)
        /// </summary>
        public string BaseDimensions => $"{BaseWidth}x{BaseHeight}";

        /// <summary>
        /// Scale label for filter (e.g., "1x", "2x")
        /// </summary>
        public string ScaleLabel => $"{_scaleFactor}x";

        private void UpdateScaleFactor()
        {
            // Detect scale factor by finding GCD pattern
            _scaleFactor = DetectScaleFactor(_width, _height);
            OnPropertyChanged(nameof(ScaleFactor));
            OnPropertyChanged(nameof(BaseWidth));
            OnPropertyChanged(nameof(BaseHeight));
            OnPropertyChanged(nameof(BaseDimensions));
            OnPropertyChanged(nameof(Dimensions));
            OnPropertyChanged(nameof(ScaleLabel));
        }

        /// <summary>
        /// Detect scale factor from dimensions
        /// Common pixel art scales: 1x, 2x, 3x, 4x, 5x, 6x, 8x, 10x
        /// </summary>
        private static int DetectScaleFactor(int width, int height)
        {
            if (width <= 0 || height <= 0) return 1;

            // Common scale factors to check
            int[] scales = { 10, 8, 6, 5, 4, 3, 2, 1 };

            foreach (var scale in scales)
            {
                if (width % scale == 0 && height % scale == 0)
                {
                    int baseW = width / scale;
                    int baseH = height / scale;
                    
                    // Typical pixel art base sizes: 8-512 pixels
                    if (baseW >= 8 && baseW <= 512 && baseH >= 8 && baseH <= 512)
                    {
                        return scale;
                    }
                }
            }

            return 1;
        }

        public int ColorCount
        {
            get => _colorCount;
            set { _colorCount = value; OnPropertyChanged(); }
        }

        public DateTime LastModified
        {
            get => _lastModified;
            set { _lastModified = value; OnPropertyChanged(); }
        }

        public byte[]? ThumbnailData
        {
            get => _thumbnailData;
            set { _thumbnailData = value; OnPropertyChanged(); }
        }

        /// <summary>
        /// Whether this image is already assigned to a level
        /// </summary>
        public bool IsAssigned
        {
            get => _isAssigned;
            set { _isAssigned = value; OnPropertyChanged(); }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
