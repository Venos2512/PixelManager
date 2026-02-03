using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Microsoft.Extensions.Caching.Memory;

namespace PixelArtManager.Services
{
    public class ImageCacheService
    {
        private readonly IMemoryCache _cache;
        
        public ImageCacheService()
        {
            _cache = new MemoryCache(new MemoryCacheOptions
            {
                SizeLimit = 100 // Cache up to 100 full size images
            });
        }

        public async Task<BitmapImage?> LoadImageAsync(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return null;

            if (_cache.TryGetValue(filePath, out BitmapImage? cachedImage))
            {
                return cachedImage;
            }

            return await Task.Run(() =>
            {
                try
                {
                    var image = new BitmapImage();
                    image.BeginInit();
                    image.CacheOption = BitmapCacheOption.OnLoad;
                    image.UriSource = new Uri(filePath);
                    image.EndInit();
                    image.Freeze();

                    var cacheEntryOptions = new MemoryCacheEntryOptions()
                        .SetSize(1) // Each image counts as Size 1
                        .SetSlidingExpiration(TimeSpan.FromMinutes(10));

                    _cache.Set(filePath, image, cacheEntryOptions);

                    return image;
                }
                catch
                {
                    return null;
                }
            });
        }

        public void Clear()
        {
            if (_cache is MemoryCache memoryCache)
            {
                memoryCache.Compact(100);
            }
        }
    }
}
