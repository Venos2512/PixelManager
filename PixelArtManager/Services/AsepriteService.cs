using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using PixelArtManager.Models;

namespace PixelArtManager.Services
{
    public class AsepriteService
    {
        private readonly AppSettings _settings;
        private readonly Dictionary<int, string> _openedFiles = new();

        public event EventHandler<string>? FileFocused;
        public event EventHandler? AllProcessesClosed;

        public AsepriteService(AppSettings settings)
        {
            _settings = settings;
        }

        public bool IsAsepriteConfigured => !string.IsNullOrEmpty(_settings.AsepritePath) && File.Exists(_settings.AsepritePath);

        public bool OpenFile(string filePath)
        {
            if (!IsAsepriteConfigured)
            {
                throw new InvalidOperationException("Aseprite path is not configured. Please configure it in Settings.");
            }

            if (!File.Exists(filePath))
            {
                throw new FileNotFoundException($"File not found: {filePath}");
            }

            try
            {
                var processInfo = new ProcessStartInfo
                {
                    FileName = _settings.AsepritePath,
                    Arguments = $"\"{filePath}\"",
                    UseShellExecute = true
                };

                var process = Process.Start(processInfo);
                if (process != null)
                {
                    _openedFiles[process.Id] = filePath;
                    process.EnableRaisingEvents = true;
                    process.Exited += (s, e) => OnProcessExited(process.Id);
                    return true;
                }
            }
            catch (Exception ex)
            {
                throw new Exception($"Failed to open Aseprite: {ex.Message}", ex);
            }

            return false;
        }

        public string? GetFocusedFilePath()
        {
            var focusedWindow = GetForegroundWindow();
            if (focusedWindow == IntPtr.Zero) return null;

            GetWindowThreadProcessId(focusedWindow, out uint processId);

            if (_openedFiles.TryGetValue((int)processId, out var filePath))
            {
                return filePath;
            }

            // Try to get file from window title
            var title = GetWindowTitle(focusedWindow);
            if (!string.IsNullOrEmpty(title))
            {
                // Aseprite window title usually contains the file name
                foreach (var kvp in _openedFiles)
                {
                    var fileName = Path.GetFileName(kvp.Value);
                    if (title.Contains(fileName, StringComparison.OrdinalIgnoreCase))
                    {
                        return kvp.Value;
                    }
                }
            }

            return null;
        }

        public bool IsAsepriteRunning()
        {
            CleanupExitedProcesses();
            return _openedFiles.Count > 0;
        }

        public List<string> GetOpenedFiles()
        {
            CleanupExitedProcesses();
            return _openedFiles.Values.ToList();
        }

        private void OnProcessExited(int processId)
        {
            _openedFiles.Remove(processId);
            
            if (_openedFiles.Count == 0)
            {
                AllProcessesClosed?.Invoke(this, EventArgs.Empty);
            }
        }

        private void CleanupExitedProcesses()
        {
            var toRemove = new List<int>();
            
            foreach (var processId in _openedFiles.Keys)
            {
                try
                {
                    Process.GetProcessById(processId);
                }
                catch
                {
                    toRemove.Add(processId);
                }
            }

            foreach (var id in toRemove)
            {
                _openedFiles.Remove(id);
            }
        }

        private string GetWindowTitle(IntPtr hwnd)
        {
            int length = GetWindowTextLength(hwnd);
            if (length == 0) return string.Empty;

            var sb = new StringBuilder(length + 1);
            GetWindowText(hwnd, sb, sb.Capacity);
            return sb.ToString();
        }

        // Win32 API imports
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);

        [DllImport("user32.dll")]
        private static extern int GetWindowTextLength(IntPtr hWnd);
    }
}
