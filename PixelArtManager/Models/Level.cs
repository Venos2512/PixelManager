using System;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;

namespace PixelArtManager.Models
{
    public enum Difficulty
    {
        Tutorial,
        Easy,
        Medium,
        Hard,
        VeryHard
    }

    public enum LevelStatus
    {
        None,
        Assigned
    }

    public class Level : INotifyPropertyChanged
    {
        private int _levelNumber;
        private Difficulty _difficulty;
        private string _colors = "0";
        private string _size = "20x20";
        private string? _imagePath;
        private string? _assignedImagePath;
        private LevelStatus _status;
        private byte[]? _thumbnailData;
        private int _matchingImageCount;

        public int LevelNumber
        {
            get => _levelNumber;
            set { _levelNumber = value; OnPropertyChanged(); }
        }

        public Difficulty Difficulty
        {
            get => _difficulty;
            set { _difficulty = value; OnPropertyChanged(); }
        }

        /// <summary>
        /// Colors requirement - can be single value like "5" or range like "5-7"
        /// </summary>
        public string Colors
        {
            get => _colors;
            set { _colors = value ?? "0"; OnPropertyChanged(); OnPropertyChanged(nameof(ColorsDisplay)); }
        }

        /// <summary>
        /// Display text for colors (same as Colors)
        /// </summary>
        public string ColorsDisplay => Colors;

        /// <summary>
        /// Number of images in gallery that match this level's requirements
        /// </summary>
        public int MatchingImageCount
        {
            get => _matchingImageCount;
            set { _matchingImageCount = value; OnPropertyChanged(); OnPropertyChanged(nameof(MatchingImageCountText)); }
        }

        /// <summary>
        /// Text to show when no image is assigned
        /// </summary>
        public string MatchingImageCountText => $"{MatchingImageCount} ảnh phù hợp";

        /// <summary>
        /// Parse color range and return min/max values
        /// </summary>
        public (int min, int max) GetColorRange()
        {
            if (string.IsNullOrEmpty(Colors)) return (0, 0);
            
            // Handle range like "5-7"
            if (Colors.Contains('-'))
            {
                var parts = Colors.Split('-');
                if (parts.Length == 2 && 
                    int.TryParse(parts[0].Trim(), out var min) && 
                    int.TryParse(parts[1].Trim(), out var max))
                {
                    return (min, max);
                }
            }
            
            // Handle single value like "5"
            if (int.TryParse(Colors.Trim(), out var single))
            {
                return (single, single);
            }
            
            return (0, 0);
        }

        /// <summary>
        /// Check if an image's color count matches this level's requirement
        /// </summary>
        public bool MatchesColorCount(int imageColorCount)
        {
            var (min, max) = GetColorRange();
            return imageColorCount >= min && imageColorCount <= max;
        }

        /// <summary>
        /// Check if image dimensions match this level's size requirement
        /// Supports multiple sizes separated by semicolon: "25x25;25x30"
        /// Returns true if image matches ANY of the specified sizes
        /// </summary>
        public bool MatchesSize(string imageDimensions)
        {
            if (string.IsNullOrEmpty(Size) || string.IsNullOrEmpty(imageDimensions))
                return false;

            // Split by semicolon to support multiple sizes
            var allowedSizes = Size.Split(';', StringSplitOptions.RemoveEmptyEntries)
                                   .Select(s => s.Trim())
                                   .ToArray();

            // Check if image dimensions match ANY of the allowed sizes
            return allowedSizes.Any(size => size.Equals(imageDimensions, StringComparison.OrdinalIgnoreCase));
        }

        public string Size
        {
            get => _size;
            set { _size = value; OnPropertyChanged(); }
        }

        public string? ImagePath
        {
            get => _imagePath;
            set { _imagePath = value; OnPropertyChanged(); }
        }

        public string? AssignedImagePath
        {
            get => _assignedImagePath;
            set 
            { 
                _assignedImagePath = value; 
                OnPropertyChanged();
                Status = string.IsNullOrEmpty(value) ? LevelStatus.None : LevelStatus.Assigned;
            }
        }

        public LevelStatus Status
        {
            get => _status;
            set { _status = value; OnPropertyChanged(); }
        }

        public byte[]? ThumbnailData
        {
            get => _thumbnailData;
            set { _thumbnailData = value; OnPropertyChanged(); }
        }

        public string? AssignedImageName => 
            string.IsNullOrEmpty(AssignedImagePath) ? null : System.IO.Path.GetFileName(AssignedImagePath);

        public Level Clone()
        {
            return new Level
            {
                LevelNumber = this.LevelNumber,
                Difficulty = this.Difficulty,
                Colors = this.Colors,
                Size = this.Size,
                ImagePath = this.ImagePath,
                AssignedImagePath = this.AssignedImagePath,
                Status = this.Status,
                ThumbnailData = this.ThumbnailData,
                MatchingImageCount = this.MatchingImageCount
            };
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
