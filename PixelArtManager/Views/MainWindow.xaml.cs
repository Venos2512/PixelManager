using System.Windows;
using PixelArtManager.ViewModels;

namespace PixelArtManager.Views
{
    public partial class MainWindow : Window
    {
        private readonly MainViewModel _viewModel;
        private MonitorWindow? _monitorWindow;

        public MainWindow()
        {
            InitializeComponent();
            
            _viewModel = new MainViewModel();
            DataContext = _viewModel;

            _viewModel.SettingsRequested += OnSettingsRequested;
            _viewModel.MonitorRequested += OnMonitorRequested;

            Loaded += OnLoaded;
            Closed += OnClosed;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            _viewModel.LoadGallery();
            _viewModel.UpdateMatchingImageCounts();
        }

        private void OnSettingsRequested(object? sender, System.EventArgs e)
        {
            var settingsWindow = new SettingsWindow
            {
                Owner = this
            };
            
            if (settingsWindow.ShowDialog() == true)
            {
                // Reload gallery with new settings
                _viewModel.LoadGallery();
            }
        }

        private void OnMonitorRequested(object? sender, string filePath)
        {
            if (_monitorWindow == null || !_monitorWindow.IsVisible)
            {
                _monitorWindow = new MonitorWindow();
                _monitorWindow.Closed += (s, e) => _monitorWindow = null;
            }

            _monitorWindow.StartMonitoring(filePath);
            _monitorWindow.Show();
        }

        private void OnClosed(object? sender, System.EventArgs e)
        {
            _monitorWindow?.Close();
        }
    }
}
