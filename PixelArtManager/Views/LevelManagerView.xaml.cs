using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using PixelArtManager.Models;
using PixelArtManager.ViewModels;

namespace PixelArtManager.Views
{
    public partial class LevelManagerView : UserControl
    {
        public LevelManagerView()
        {
            InitializeComponent();
        }

        private void OnDragOver(object sender, DragEventArgs e)
        {
            // Check for PixelArtImage from Gallery
            if (e.Data.GetDataPresent("PixelArtImage"))
            {
                e.Effects = DragDropEffects.Copy;
                DropOverlay.Visibility = Visibility.Visible;
                e.Handled = true;
                return;
            }
            
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                var files = (string[])e.Data.GetData(DataFormats.FileDrop);
                var validFiles = files.Any(f => 
                    f.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                    f.EndsWith(".csv", StringComparison.OrdinalIgnoreCase));
                
                e.Effects = validFiles ? DragDropEffects.Copy : DragDropEffects.None;
                DropOverlay.Visibility = validFiles ? Visibility.Visible : Visibility.Collapsed;
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }
            e.Handled = true;
        }

        private void OnDrop(object sender, DragEventArgs e)
        {
            DropOverlay.Visibility = Visibility.Collapsed;
            
            // Handle PixelArtImage from Gallery
            if (e.Data.GetDataPresent("PixelArtImage"))
            {
                var image = e.Data.GetData("PixelArtImage") as PixelArtImage;
                if (image != null && DataContext is LevelManagerViewModel viewModel)
                {
                    viewModel.HandleImageDrop(image);
                }
                e.Handled = true;
                return;
            }
            
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                var files = (string[])e.Data.GetData(DataFormats.FileDrop);
                if (DataContext is LevelManagerViewModel viewModel)
                {
                    viewModel.HandleFileDrop(files);
                }
            }
        }

        private void OnDragLeave(object sender, DragEventArgs e)
        {
            DropOverlay.Visibility = Visibility.Collapsed;
        }
    }

    // Static class to provide Difficulty enum values for XAML binding
    public static class DifficultyValues
    {
        public static Difficulty[] All { get; } = Enum.GetValues<Difficulty>();
    }
}
