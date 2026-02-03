using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using PixelArtManager.Models;
using PixelArtManager.ViewModels;

namespace PixelArtManager.Views
{
    public partial class GalleryView : UserControl
    {
        private DateTime _lastClickTime;
        private object? _lastClickedItem;
        private Point _dragStartPoint;
        private bool _isDragging;

        public GalleryView()
        {
            InitializeComponent();
        }

        private void OnImageClick(object sender, MouseButtonEventArgs e)
        {
            if (sender is FrameworkElement element && element.DataContext is PixelArtImage image)
            {
                if (DataContext is GalleryViewModel viewModel)
                {
                    viewModel.SelectedImage = image;
                }
                _dragStartPoint = e.GetPosition(this);
                _isDragging = false;
            }
        }

        private void OnImageMouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed && !_isDragging)
            {
                var currentPos = e.GetPosition(this);
                var diff = currentPos - _dragStartPoint;

                if (Math.Abs(diff.X) > SystemParameters.MinimumHorizontalDragDistance ||
                    Math.Abs(diff.Y) > SystemParameters.MinimumVerticalDragDistance)
                {
                    if (sender is FrameworkElement element && element.DataContext is PixelArtImage image)
                    {
                        _isDragging = true;
                        var data = new DataObject("PixelArtImage", image);
                        data.SetData(DataFormats.StringFormat, image.FilePath);
                        DragDrop.DoDragDrop(element, data, DragDropEffects.Copy);
                        _isDragging = false;
                    }
                }
            }
        }

        private void OnImageMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_isDragging) return;
            
            if (sender is FrameworkElement element && element.DataContext is PixelArtImage image)
            {
                var now = DateTime.Now;
                
                // Check for double click
                if (_lastClickedItem == image && (now - _lastClickTime).TotalMilliseconds < 500)
                {
                    if (DataContext is GalleryViewModel viewModel)
                    {
                        viewModel.OnImageDoubleClick(image);
                    }
                    _lastClickedItem = null;
                }
                else
                {
                    _lastClickedItem = image;
                    _lastClickTime = now;
                }
            }
        }

        private void OnAssignToLevel(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem menuItem && 
                menuItem.DataContext is PixelArtImage image &&
                DataContext is GalleryViewModel viewModel)
            {
                viewModel.SelectedImage = image;
                viewModel.AssignSelectedToLevel();
            }
        }

        private void OnScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (sender is ScrollViewer scrollViewer && DataContext is GalleryViewModel viewModel)
            {
                // Auto-load more when scrolling near bottom (within 200px)
                var offset = scrollViewer.VerticalOffset;
                var viewport = scrollViewer.ViewportHeight;
                var extent = scrollViewer.ExtentHeight;

                if (extent > 0 && offset + viewport >= extent - 200)
                {
                    if (viewModel.HasMoreImages && viewModel.LoadMoreImagesCommand.CanExecute(null))
                    {
                        viewModel.LoadMoreImagesCommand.Execute(null);
                    }
                }
            }
        }
    }
}
