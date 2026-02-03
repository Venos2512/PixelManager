using System.Windows;
using System.Windows.Input;
using PixelArtManager.Models;
using PixelArtManager.Services;
using PixelArtManager.ViewModels;

namespace PixelArtManager.Views
{
    public partial class MonitorWindow : Window
    {
        private readonly MonitorViewModel _viewModel;

        public MonitorWindow()
        {
            InitializeComponent();

            var settings = AppSettings.Load();
            var imageAnalyzer = new ImageAnalyzerService();
            var asepriteService = new AsepriteService(settings);
            var fileWatcher = new FileWatcherService();

            _viewModel = new MonitorViewModel(imageAnalyzer, asepriteService, fileWatcher);
            DataContext = _viewModel;

            _viewModel.CloseRequested += OnCloseRequested;

            // Position window at bottom-right corner of screen
            Loaded += OnLoaded;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            var workArea = SystemParameters.WorkArea;
            Left = workArea.Right - Width - 20;
            Top = workArea.Bottom - Height - 20;
        }

        public void StartMonitoring(string filePath)
        {
            _viewModel.StartMonitoring(filePath);
        }

        private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
            {
                DragMove();
            }
        }

        private void OnCloseClick(object sender, RoutedEventArgs e)
        {
            _viewModel.StopMonitoring();
            Hide();
        }

        private void OnCloseRequested(object? sender, System.EventArgs e)
        {
            Dispatcher.Invoke(() =>
            {
                Hide();
            });
        }

        protected override void OnClosed(System.EventArgs e)
        {
            _viewModel.Dispose();
            base.OnClosed(e);
        }
    }
}
