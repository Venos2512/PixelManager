using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace PixelArtManager.Models
{
    public class FilterItem : INotifyPropertyChanged
    {
        private string _value = string.Empty;
        private string _displayText = string.Empty;
        private int _count;
        private bool _isSelected;

        public string Value
        {
            get => _value;
            set { _value = value; OnPropertyChanged(); }
        }

        public string DisplayText
        {
            get => _displayText;
            set { _displayText = value; OnPropertyChanged(); }
        }

        public int Count
        {
            get => _count;
            set { _count = value; OnPropertyChanged(); OnPropertyChanged(nameof(DisplayWithCount)); }
        }

        public string DisplayWithCount => $"{DisplayText} ({Count})";

        public bool IsSelected
        {
            get => _isSelected;
            set { _isSelected = value; OnPropertyChanged(); }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    public class SizeFilterItem : FilterItem
    {
        public int Width { get; set; }
        public int Height { get; set; }
        
        // Scale ratio: smaller dimension as scale factor
        public double ScaleRatio => Width > 0 && Height > 0 
            ? System.Math.Min(Width, Height) / 10.0 
            : 1.0;
    }

    public class ColorFilterItem : FilterItem
    {
        public int MinColors { get; set; }
        public int MaxColors { get; set; }
    }
}
