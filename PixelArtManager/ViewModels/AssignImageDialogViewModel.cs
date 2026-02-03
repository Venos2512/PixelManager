using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using PixelArtManager.Commands;
using PixelArtManager.Models;

namespace PixelArtManager.ViewModels
{
    public class SelectableImage : ViewModelBase
    {
        private bool _isSelected;
        private bool _isMatch;

        public PixelArtImage Image { get; }
        
        public string FileName => Image.FileName;
        public string BaseDimensions => Image.BaseDimensions;
        public int ColorCount => Image.ColorCount;
        public byte[]? ThumbnailData => Image.ThumbnailData;

        public bool IsSelected
        {
            get => _isSelected;
            set => SetProperty(ref _isSelected, value);
        }

        public bool IsMatch
        {
            get => _isMatch;
            set => SetProperty(ref _isMatch, value);
        }

        public SelectableImage(PixelArtImage image)
        {
            Image = image;
        }
    }

    public class AssignImageDialogViewModel : ViewModelBase
    {
        private readonly Level _level;
        private readonly IEnumerable<PixelArtImage> _allImages;
        private string _searchText = string.Empty;
        private bool _matchRequirements = true;
        private bool _showOnlyUnassigned;
        private SelectableImage? _selectedImage;
        private readonly HashSet<string> _assignedPaths;

        public ObservableCollection<SelectableImage> FilteredImages { get; } = new();

        public string DialogTitle => $"Assign Image to Level {_level.LevelNumber}";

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

        public bool MatchRequirements
        {
            get => _matchRequirements;
            set
            {
                if (SetProperty(ref _matchRequirements, value))
                {
                    ApplyFilter();
                }
            }
        }

        public bool ShowOnlyUnassigned
        {
            get => _showOnlyUnassigned;
            set
            {
                if (SetProperty(ref _showOnlyUnassigned, value))
                {
                    ApplyFilter();
                }
            }
        }

        public SelectableImage? SelectedImage
        {
            get => _selectedImage;
            set
            {
                if (_selectedImage != null) _selectedImage.IsSelected = false;
                if (SetProperty(ref _selectedImage, value))
                {
                    if (value != null) value.IsSelected = true;
                    OnPropertyChanged(nameof(HasSelection));
                }
            }
        }

        public bool HasSelection => _selectedImage != null;

        public ICommand AssignCommand { get; }

        public event EventHandler<PixelArtImage>? ImageAssigned;

        public AssignImageDialogViewModel(Level level, IEnumerable<PixelArtImage> allImages, IEnumerable<string> assignedPaths)
        {
            _level = level;
            _allImages = allImages;
            _assignedPaths = new HashSet<string>(assignedPaths, StringComparer.OrdinalIgnoreCase);

            AssignCommand = new RelayCommand(DoAssign, () => HasSelection);

            ApplyFilter();
        }

        private void ApplyFilter()
        {
            FilteredImages.Clear();
            SelectedImage = null;

            // Always exclude assigned images first for performance
            var filtered = _allImages
                .Where(i => !_assignedPaths.Contains(i.FilePath))
                .AsEnumerable();

            // Search filter
            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                var search = SearchText.ToLower();
                filtered = filtered.Where(i => i.FileName.ToLower().Contains(search));
            }

            // Match requirements filter
            if (MatchRequirements)
            {
                filtered = filtered.Where(i => 
                    _level.MatchesColorCount(i.ColorCount) && 
                    _level.MatchesSize(i.BaseDimensions));
            }

            // Note: ShowOnlyUnassigned is now redundant since we always filter unassigned first
            // But keep it for backward compatibility (it will just do nothing)

            foreach (var image in filtered.OrderBy(i => i.FileName))
            {
                var selectable = new SelectableImage(image)
                {
                    IsMatch = _level.MatchesColorCount(image.ColorCount) && _level.MatchesSize(image.BaseDimensions)
                };
                FilteredImages.Add(selectable);
            }
        }

        public void SelectImage(SelectableImage image)
        {
            SelectedImage = image;
        }

        private void DoAssign()
        {
            if (SelectedImage != null)
            {
                ImageAssigned?.Invoke(this, SelectedImage.Image);
            }
        }
    }
}
