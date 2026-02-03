using System.Windows.Media;

namespace PixelArtManager.Models
{
    public class ColorInfo
    {
        public Color Color { get; set; }
        public int PixelCount { get; set; }
        public double Percentage { get; set; }
        
        public string HexCode => $"#{Color.R:X2}{Color.G:X2}{Color.B:X2}";
        
        public SolidColorBrush ColorBrush => new SolidColorBrush(Color);
    }
}
