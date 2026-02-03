using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using PixelArtManager.Models;
using WpfColor = System.Windows.Media.Color;

namespace PixelArtManager.Services
{
    public class ImageAnalyzerService
    {
        public PixelArtImage AnalyzeImage(string filePath)
        {
            var image = new PixelArtImage
            {
                FilePath = filePath,
                LastModified = File.GetLastWriteTime(filePath)
            };

            try
            {
                using var bitmap = new Bitmap(filePath);
                image.Width = bitmap.Width;
                image.Height = bitmap.Height;
                
                var colors = GetUniqueColors(bitmap);
                image.ColorCount = colors.Count;
                image.ThumbnailData = GenerateThumbnail(bitmap, 100, 100);
            }
            catch
            {
                // Return partial info if image analysis fails
            }

            return image;
        }

        public List<ColorInfo> GetColorStatistics(string filePath)
        {
            var colorStats = new List<ColorInfo>();
            
            try
            {
                using var bitmap = new Bitmap(filePath);
                var colorCounts = new Dictionary<int, int>();
                int totalPixels = 0;

                var bitmapData = bitmap.LockBits(
                    new Rectangle(0, 0, bitmap.Width, bitmap.Height),
                    ImageLockMode.ReadOnly,
                    PixelFormat.Format32bppArgb);

                try
                {
                    int bytes = Math.Abs(bitmapData.Stride) * bitmap.Height;
                    byte[] pixels = new byte[bytes];
                    Marshal.Copy(bitmapData.Scan0, pixels, 0, bytes);

                    for (int i = 0; i < pixels.Length; i += 4)
                    {
                        byte a = pixels[i + 3];
                        if (a == 0) continue; // Skip transparent pixels

                        int colorKey = (pixels[i + 3] << 24) | (pixels[i + 2] << 16) | (pixels[i + 1] << 8) | pixels[i];
                        
                        if (colorCounts.ContainsKey(colorKey))
                            colorCounts[colorKey]++;
                        else
                            colorCounts[colorKey] = 1;

                        totalPixels++;
                    }
                }
                finally
                {
                    bitmap.UnlockBits(bitmapData);
                }

                foreach (var kvp in colorCounts)
                {
                    byte b = (byte)(kvp.Key & 0xFF);
                    byte g = (byte)((kvp.Key >> 8) & 0xFF);
                    byte r = (byte)((kvp.Key >> 16) & 0xFF);
                    byte a = (byte)((kvp.Key >> 24) & 0xFF);

                    colorStats.Add(new ColorInfo
                    {
                        Color = WpfColor.FromArgb(a, r, g, b),
                        PixelCount = kvp.Value,
                        Percentage = totalPixels > 0 ? (double)kvp.Value / totalPixels * 100 : 0
                    });
                }

                colorStats.Sort((a, b) => b.PixelCount.CompareTo(a.PixelCount));
            }
            catch
            {
                // Return empty list if analysis fails
            }

            return colorStats;
        }

        public (int width, int height, int colorCount) GetImageInfo(string filePath)
        {
            try
            {
                using var bitmap = new Bitmap(filePath);
                var colors = GetUniqueColors(bitmap);
                return (bitmap.Width, bitmap.Height, colors.Count);
            }
            catch
            {
                return (0, 0, 0);
            }
        }

        private HashSet<int> GetUniqueColors(Bitmap bitmap)
        {
            var colors = new HashSet<int>();
            
            var bitmapData = bitmap.LockBits(
                new Rectangle(0, 0, bitmap.Width, bitmap.Height),
                ImageLockMode.ReadOnly,
                PixelFormat.Format32bppArgb);

            try
            {
                int bytes = Math.Abs(bitmapData.Stride) * bitmap.Height;
                byte[] pixels = new byte[bytes];
                Marshal.Copy(bitmapData.Scan0, pixels, 0, bytes);

                for (int i = 0; i < pixels.Length; i += 4)
                {
                    byte a = pixels[i + 3];
                    if (a == 0) continue; // Skip transparent pixels

                    int colorKey = (pixels[i + 2] << 16) | (pixels[i + 1] << 8) | pixels[i];
                    colors.Add(colorKey);
                }
            }
            finally
            {
                bitmap.UnlockBits(bitmapData);
            }

            return colors;
        }

        public byte[] GenerateThumbnail(string filePath, int maxWidth, int maxHeight)
        {
            try
            {
                using var bitmap = new Bitmap(filePath);
                return GenerateThumbnail(bitmap, maxWidth, maxHeight);
            }
            catch
            {
                return Array.Empty<byte>();
            }
        }

        private byte[] GenerateThumbnail(Bitmap bitmap, int maxWidth, int maxHeight)
        {
            try
            {
                // Calculate aspect ratio preserving size
                double ratioX = (double)maxWidth / bitmap.Width;
                double ratioY = (double)maxHeight / bitmap.Height;
                double ratio = Math.Min(ratioX, ratioY);

                int newWidth = Math.Max(1, (int)(bitmap.Width * ratio));
                int newHeight = Math.Max(1, (int)(bitmap.Height * ratio));

                using var thumbnail = new Bitmap(newWidth, newHeight);
                using (var graphics = Graphics.FromImage(thumbnail))
                {
                    graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
                    graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                    graphics.DrawImage(bitmap, 0, 0, newWidth, newHeight);
                }

                using var ms = new MemoryStream();
                thumbnail.Save(ms, ImageFormat.Png);
                return ms.ToArray();
            }
            catch
            {
                return Array.Empty<byte>();
            }
        }

        public BitmapImage? ByteArrayToBitmapImage(byte[]? data)
        {
            if (data == null || data.Length == 0) return null;

            try
            {
                var image = new BitmapImage();
                using var ms = new MemoryStream(data);
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = ms;
                image.EndInit();
                image.Freeze();
                return image;
            }
            catch
            {
                return null;
            }
        }
    }
}
