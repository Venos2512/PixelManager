using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace PixelArtManager.Models
{
    public class AppSettings
    {
        public string AsepritePath { get; set; } = string.Empty;
        public string DefaultProjectFolder { get; set; } = string.Empty;
        public List<string> RecentProjects { get; set; } = new();
        public CsvColumnMapping CsvMapping { get; set; } = new();

        private static readonly string SettingsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "PixelArtManager",
            "appsettings.json"
        );

        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(SettingsPath))
                {
                    var json = File.ReadAllText(SettingsPath);
                    return JsonConvert.DeserializeObject<AppSettings>(json) ?? new AppSettings();
                }
            }
            catch
            {
                // Return default settings if loading fails
            }
            return new AppSettings();
        }

        public void Save()
        {
            try
            {
                var directory = Path.GetDirectoryName(SettingsPath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }
                var json = JsonConvert.SerializeObject(this, Formatting.Indented);
                File.WriteAllText(SettingsPath, json);
            }
            catch
            {
                // Silently fail if saving fails
            }
        }
    }

    public class CsvColumnMapping
    {
        public int LevelColumn { get; set; } = 0;
        public int DifficultyColumn { get; set; } = 1;
        public int ColorsColumn { get; set; } = 2;
        public int SizeColumn { get; set; } = 3;
        public int ImagePathColumn { get; set; } = 4;
        public int StatusColumn { get; set; } = 5;
        
        /// <summary>
        /// Regex pattern to extract level number from image filename
        /// Default: Paint_Lv\((\d+)\) matches "Paint_Lv(92).png" → 92
        /// </summary>
        public string AutoAssignPattern { get; set; } = @"Paint_Lv\((\d+)\)";
    }
}
