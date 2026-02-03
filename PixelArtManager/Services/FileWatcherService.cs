using System;
using System.IO;

namespace PixelArtManager.Services
{
    public class FileWatcherService : IDisposable
    {
        private FileSystemWatcher? _watcher;
        private string? _currentPath;
        private bool _disposed;

        public event EventHandler<string>? FileChanged;

        public void StartWatching(string filePath)
        {
            StopWatching();

            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                return;

            _currentPath = filePath;
            var directory = Path.GetDirectoryName(filePath);
            var fileName = Path.GetFileName(filePath);

            if (string.IsNullOrEmpty(directory)) return;

            _watcher = new FileSystemWatcher(directory, fileName)
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size,
                EnableRaisingEvents = true
            };

            _watcher.Changed += OnFileChanged;
        }

        public void StartWatchingFolder(string folderPath)
        {
            StopWatching();

            if (string.IsNullOrEmpty(folderPath) || !Directory.Exists(folderPath))
                return;

            _watcher = new FileSystemWatcher(folderPath, "*.png")
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
                EnableRaisingEvents = true,
                IncludeSubdirectories = true
            };

            _watcher.Changed += OnFileChanged;
            _watcher.Created += OnFileChanged;
            _watcher.Deleted += OnFileChanged;
            _watcher.Renamed += (s, e) => FileChanged?.Invoke(this, e.FullPath);
        }

        private void OnFileChanged(object sender, FileSystemEventArgs e)
        {
            // Debounce - only fire if the file is accessible (not still being written)
            try
            {
                using var fs = File.Open(e.FullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                FileChanged?.Invoke(this, e.FullPath);
            }
            catch
            {
                // File still being written, ignore
            }
        }

        public void StopWatching()
        {
            if (_watcher != null)
            {
                _watcher.EnableRaisingEvents = false;
                _watcher.Changed -= OnFileChanged;
                _watcher.Dispose();
                _watcher = null;
            }
            _currentPath = null;
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                StopWatching();
                _disposed = true;
            }
        }
    }
}
