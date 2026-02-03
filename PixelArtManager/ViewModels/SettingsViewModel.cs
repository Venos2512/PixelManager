using System;
using System.IO;
using System.Windows.Input;
using Microsoft.Win32;
using PixelArtManager.Commands;
using PixelArtManager.Models;

namespace PixelArtManager.ViewModels
{
    public class SettingsViewModel : ViewModelBase
    {
        private AppSettings _settings;
        private string _asepritePath = string.Empty;
        private string _defaultProjectFolder = string.Empty;
        private bool _isAsepriteValid;
        private bool _isFolderValid;
        
        // CSV Column Mapping
        private int _levelColumn;
        private int _difficultyColumn;
        private int _colorsColumn;
        private int _sizeColumn;
        private int _imagePathColumn;
        private int _statusColumn;
        private string _autoAssignPattern = string.Empty;

        public string AsepritePath
        {
            get => _asepritePath;
            set
            {
                if (SetProperty(ref _asepritePath, value))
                {
                    IsAsepriteValid = File.Exists(value);
                }
            }
        }

        public string DefaultProjectFolder
        {
            get => _defaultProjectFolder;
            set
            {
                if (SetProperty(ref _defaultProjectFolder, value))
                {
                    IsFolderValid = Directory.Exists(value);
                }
            }
        }

        public bool IsAsepriteValid
        {
            get => _isAsepriteValid;
            set => SetProperty(ref _isAsepriteValid, value);
        }

        public bool IsFolderValid
        {
            get => _isFolderValid;
            set => SetProperty(ref _isFolderValid, value);
        }

        // CSV Column Properties
        public int LevelColumn
        {
            get => _levelColumn;
            set => SetProperty(ref _levelColumn, value);
        }

        public int DifficultyColumn
        {
            get => _difficultyColumn;
            set => SetProperty(ref _difficultyColumn, value);
        }

        public int ColorsColumn
        {
            get => _colorsColumn;
            set => SetProperty(ref _colorsColumn, value);
        }

        public int SizeColumn
        {
            get => _sizeColumn;
            set => SetProperty(ref _sizeColumn, value);
        }

        public int ImagePathColumn
        {
            get => _imagePathColumn;
            set => SetProperty(ref _imagePathColumn, value);
        }

        public int StatusColumn
        {
            get => _statusColumn;
            set => SetProperty(ref _statusColumn, value);
        }

        public string AutoAssignPattern
        {
            get => _autoAssignPattern;
            set => SetProperty(ref _autoAssignPattern, value);
        }

        public ICommand BrowseAsepriteCommand { get; }
        public ICommand BrowseFolderCommand { get; }
        public ICommand SaveCommand { get; }
        public ICommand CancelCommand { get; }

        public event EventHandler? SaveRequested;
        public event EventHandler? CancelRequested;

        public SettingsViewModel()
        {
            _settings = AppSettings.Load();
            AsepritePath = _settings.AsepritePath;
            DefaultProjectFolder = _settings.DefaultProjectFolder;
            
            // Load CSV mapping
            LevelColumn = _settings.CsvMapping.LevelColumn;
            DifficultyColumn = _settings.CsvMapping.DifficultyColumn;
            ColorsColumn = _settings.CsvMapping.ColorsColumn;
            SizeColumn = _settings.CsvMapping.SizeColumn;
            ImagePathColumn = _settings.CsvMapping.ImagePathColumn;
            StatusColumn = _settings.CsvMapping.StatusColumn;
            AutoAssignPattern = _settings.CsvMapping.AutoAssignPattern;

            BrowseAsepriteCommand = new RelayCommand(BrowseAseprite);
            BrowseFolderCommand = new RelayCommand(BrowseFolder);
            SaveCommand = new RelayCommand(Save);
            CancelCommand = new RelayCommand(Cancel);
        }

        private void BrowseAseprite()
        {
            var dialog = new OpenFileDialog
            {
                Filter = "Executable Files (*.exe)|*.exe",
                Title = "Select Aseprite Executable",
                FileName = "Aseprite.exe"
            };

            // Try common Aseprite locations
            var commonPaths = new[]
            {
                @"C:\Program Files\Aseprite\Aseprite.exe",
                @"C:\Program Files (x86)\Aseprite\Aseprite.exe",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Aseprite\Aseprite.exe"),
                @"C:\Program Files (x86)\Steam\steamapps\common\Aseprite\Aseprite.exe"
            };

            foreach (var path in commonPaths)
            {
                if (File.Exists(path))
                {
                    dialog.InitialDirectory = Path.GetDirectoryName(path);
                    break;
                }
            }

            if (dialog.ShowDialog() == true)
            {
                AsepritePath = dialog.FileName;
            }
        }

        private void BrowseFolder()
        {
            var dialog = new OpenFolderDialog
            {
                Title = "Select Default Project Folder"
            };

            if (!string.IsNullOrEmpty(DefaultProjectFolder) && Directory.Exists(DefaultProjectFolder))
            {
                dialog.InitialDirectory = DefaultProjectFolder;
            }

            if (dialog.ShowDialog() == true)
            {
                DefaultProjectFolder = dialog.FolderName;
            }
        }

        private void Save()
        {
            _settings.AsepritePath = AsepritePath;
            _settings.DefaultProjectFolder = DefaultProjectFolder;
            
            // Save CSV mapping
            _settings.CsvMapping.LevelColumn = LevelColumn;
            _settings.CsvMapping.DifficultyColumn = DifficultyColumn;
            _settings.CsvMapping.ColorsColumn = ColorsColumn;
            _settings.CsvMapping.SizeColumn = SizeColumn;
            _settings.CsvMapping.ImagePathColumn = ImagePathColumn;
            _settings.CsvMapping.StatusColumn = StatusColumn;
            _settings.CsvMapping.AutoAssignPattern = AutoAssignPattern;
            
            _settings.Save();
            SaveRequested?.Invoke(this, EventArgs.Empty);
        }

        private void Cancel()
        {
            CancelRequested?.Invoke(this, EventArgs.Empty);
        }
    }
}
