using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using CsvHelper;
using CsvHelper.Configuration;
using PixelArtManager.Models;

namespace PixelArtManager.Services
{
    public class CsvService
    {
        private readonly ImageAnalyzerService _imageAnalyzer;

        public CsvService(ImageAnalyzerService imageAnalyzer)
        {
            _imageAnalyzer = imageAnalyzer;
        }

        public List<Level> ImportFromCsv(string filePath, CsvColumnMapping mapping)
        {
            var levels = new List<Level>();

            try
            {
                var config = new CsvConfiguration(CultureInfo.InvariantCulture)
                {
                    HasHeaderRecord = true,
                    MissingFieldFound = null,
                    BadDataFound = null
                };

                using var reader = new StreamReader(filePath);
                using var csv = new CsvReader(reader, config);
                
                csv.Read();
                csv.ReadHeader();

                while (csv.Read())
                {
                    try
                    {
                        var level = new Level
                        {
                            LevelNumber = csv.TryGetField<int>(mapping.LevelColumn, out var levelNum) ? levelNum : levels.Count + 1,
                            Difficulty = ParseDifficulty(csv.TryGetField<string>(mapping.DifficultyColumn, out var diff) ? diff : "Easy"),
                            Colors = csv.TryGetField<string>(mapping.ColorsColumn, out var colors) ? colors ?? "0" : "0",
                            Size = csv.TryGetField<string>(mapping.SizeColumn, out var size) ? size ?? "20x20" : "20x20",
                            ImagePath = csv.TryGetField<string>(mapping.ImagePathColumn, out var imgPath) ? imgPath : null,
                            Status = ParseStatus(csv.TryGetField<string>(mapping.StatusColumn, out var status) ? status : "")
                        };

                        // If image path exists, analyze it
                        if (!string.IsNullOrEmpty(level.ImagePath) && File.Exists(level.ImagePath))
                        {
                            var info = _imageAnalyzer.GetImageInfo(level.ImagePath);
                            level.Size = $"{info.width}x{info.height}";
                            level.Colors = info.colorCount.ToString();
                            level.ThumbnailData = _imageAnalyzer.GenerateThumbnail(level.ImagePath, 100, 100);
                            level.AssignedImagePath = level.ImagePath;
                        }

                        levels.Add(level);
                    }
                    catch
                    {
                        // Skip invalid rows
                    }
                }
            }
            catch (Exception ex)
            {
                throw new Exception($"Failed to import CSV: {ex.Message}", ex);
            }

            return levels;
        }

        public void ExportToCsv(string filePath, IEnumerable<Level> levels)
        {
            try
            {
                using var writer = new StreamWriter(filePath);
                using var csv = new CsvWriter(writer, CultureInfo.InvariantCulture);
                
                // Write header
                csv.WriteField("Level");
                csv.WriteField("Difficulty");
                csv.WriteField("Colors");
                csv.WriteField("Size");
                csv.WriteField("ImagePath");
                csv.WriteField("Status");
                csv.NextRecord();

                // Write data
                foreach (var level in levels)
                {
                    csv.WriteField(level.LevelNumber);
                    csv.WriteField(level.Difficulty.ToString());
                    csv.WriteField(level.Colors);
                    csv.WriteField(level.Size);
                    csv.WriteField(level.AssignedImagePath ?? level.ImagePath ?? "");
                    csv.WriteField(level.Status == LevelStatus.Assigned ? "Assigned" : "");
                    csv.NextRecord();
                }
            }
            catch (Exception ex)
            {
                throw new Exception($"Failed to export CSV: {ex.Message}", ex);
            }
        }

        private Difficulty ParseDifficulty(string? value)
        {
            if (string.IsNullOrEmpty(value)) return Difficulty.Easy;
            
            return value.ToLower() switch
            {
                "tutorial" => Difficulty.Tutorial,
                "easy" => Difficulty.Easy,
                "medium" => Difficulty.Medium,
                "hard" => Difficulty.Hard,
                "veryhard" => Difficulty.VeryHard,
                _ => Difficulty.Easy
            };
        }

        private LevelStatus ParseStatus(string? value)
        {
            if (string.IsNullOrEmpty(value)) return LevelStatus.None;
            
            return value.ToLower() switch
            {
                "assigned" => LevelStatus.Assigned,
                _ => LevelStatus.None
            };
        }
    }
}
