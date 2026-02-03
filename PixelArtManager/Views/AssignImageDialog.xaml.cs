using System;
using System.Windows;
using System.Windows.Input;
using PixelArtManager.Models;
using PixelArtManager.ViewModels;

namespace PixelArtManager.Views
{
    public partial class AssignImageDialog : Window
    {
        private DateTime _lastClickTime;
        private object? _lastClickedItem;

        public PixelArtImage? SelectedImage { get; private set; }

        public AssignImageDialog()
        {
            InitializeComponent();
        }

        private void OnImageClick(object sender, MouseButtonEventArgs e)
        {
            if (sender is FrameworkElement element && element.DataContext is SelectableImage selectable)
            {
                if (DataContext is AssignImageDialogViewModel viewModel)
                {
                    viewModel.SelectImage(selectable);
                }
            }
        }

        private void OnImageDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (sender is FrameworkElement element && element.DataContext is SelectableImage selectable)
            {
                var now = DateTime.Now;
                
                // Check for double click
                if (_lastClickedItem == selectable && (now - _lastClickTime).TotalMilliseconds < 500)
                {
                    // Double click - assign immediately
                    if (DataContext is AssignImageDialogViewModel viewModel)
                    {
                        viewModel.SelectImage(selectable);
                        if (viewModel.SelectedImage != null)
                        {
                            SelectedImage = viewModel.SelectedImage.Image;
                            DialogResult = true;
                            Close();
                        }
                    }
                    _lastClickedItem = null;
                }
                else
                {
                    _lastClickedItem = selectable;
                    _lastClickTime = now;
                }
            }
        }

        private void OnCancelClick(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        public void SetResult(PixelArtImage image)
        {
            SelectedImage = image;
            DialogResult = true;
            Close();
        }
    }
}
