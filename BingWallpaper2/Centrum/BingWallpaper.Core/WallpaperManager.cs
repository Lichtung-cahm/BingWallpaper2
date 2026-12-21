using BingWallpaper.Core.Model;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BingWallpaper.Core
{
    internal sealed class WallpaperManager
    {
        internal const string ArchiveUrl = "https://cn.bing.com/HPImageArchive.aspx?format=js&idx=0&n=8&mkt=zh-CN";
        private static readonly Uri BingImageHost = new Uri("https://www.bing.com");
        private static readonly HttpClient Client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            Timeout = TimeSpan.FromSeconds(20),
            MaxResponseContentBufferSize = 25 * 1024 * 1024
        };
        private static readonly SemaphoreSlim DownloadLock = new SemaphoreSlim(1);
        private static IReadOnlyList<BingImage> archive = Array.Empty<BingImage>();
        private static DateTime archiveExpires;

        public async Task<bool> SetWallpaperAsync(bool forceFromWeb, DateTime? requiredDate)
        {
            try
            {
                var picture = await FindImageAsync(requiredDate, forceFromWeb, allowOfflineCache: !requiredDate.HasValue)
                    .ConfigureAwait(false);
                if (picture.path == null)
                    return false;

                ApplyWallpaper(picture.path);
                return true;
            }
            catch (Exception ex)
            {
                CoreEngine.Current.Logger.Error(ex, "设置壁纸失败");
                return false;
            }
        }

        internal static async Task<bool> SetAlbumWallpaperAsync(WallpaperAlbum.Photo photo, CancellationToken cancellationToken)
        {
            try
            {
                var settings = CoreEngine.Current.AppSetting;
                var path = await PrepareAlbumWallpaperAsync(photo, settings.GetImagePath(),
                    GetDimensions(settings.GetSizeMode), cancellationToken).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                ApplyWallpaper(path);
                return true;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                CoreEngine.Current.Logger.Error(ex, $"设置相册壁纸失败 {photo.Date:yyyy-MM-dd}");
                return false;
            }
        }

        internal static async Task<string> PrepareAlbumWallpaperAsync(WallpaperAlbum.Photo photo, string directory,
            (int width, int height) dimensions, CancellationToken cancellationToken)
        {
            await DownloadLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                var path = Path.Combine(directory, AlbumCacheFileName(photo, dimensions));
                if (!IsCached(path, dimensions))
                {
                    var bytes = await WallpaperAlbum.DownloadFirstAsync(WallpaperAlbum.GetFullImageSources(photo),
                        cancellationToken).ConfigureAwait(false);
                    cancellationToken.ThrowIfCancellationRequested();
                    WriteImage(bytes, directory, path, dimensions, cancellationToken);
                }
                return path;
            }
            finally
            {
                DownloadLock.Release();
            }
        }

        public async Task<(Bitmap image, string copyright)> GetWallpaperImageAsync(bool forceFromWeb)
        {
            try
            {
                var picture = await FindImageAsync(null, forceFromWeb, allowOfflineCache: true).ConfigureAwait(false);
                if (picture.path != null)
                    return (await Task.Run(() => ReadBitmap(picture.path)).ConfigureAwait(false), picture.copyright);
            }
            catch (Exception ex)
            {
                CoreEngine.Current.Logger.Error(ex, "加载壁纸预览失败");
            }

            return (null, null);
        }

        public async Task<(bool success, string message)> DownloadWallpaperImageAsync(DateTime date)
        {
            try
            {
                var picture = await FindImageAsync(date.Date, false, allowOfflineCache: true).ConfigureAwait(false);
                if (picture.path != null)
                    return (true, Path.GetFileName(picture.path));

                return (false, "Bing 未提供该日期的图片");
            }
            catch (Exception ex)
            {
                CoreEngine.Current.Logger.Error(ex, "下载壁纸失败");
                return (false, "下载失败");
            }
        }

        private static async Task<(string path, string copyright)> FindImageAsync(
            DateTime? date, bool forceFromWeb, bool allowOfflineCache)
        {
            var settings = CoreEngine.Current.AppSetting;
            string directory = settings.GetImagePath();
            var dimensions = GetDimensions(settings.GetSizeMode);

            await DownloadLock.WaitAsync().ConfigureAwait(false);
            try
            {
                // 批量下载可直接使用指定日期的本地文件。
                if (date.HasValue && allowOfflineCache)
                {
                    string cached = FindCachedImage(directory, date.Value, dimensions);
                    if (cached != null)
                        return (cached, null);
                }

                try
                {
                    if (forceFromWeb || DateTime.UtcNow >= archiveExpires)
                    {
                        var json = await Client.GetStringAsync(ArchiveUrl).ConfigureAwait(false);
                        var images = ParseArchive(json);
                        if (images.Count == 0)
                            throw new InvalidDataException("Bing 未返回有效壁纸");
                        archive = images;
                        archiveExpires = DateTime.UtcNow.AddMinutes(2);
                    }

                    var item = date.HasValue ? archive.FirstOrDefault(image => image.Date == date.Value) : archive[0];
                    if (item == null)
                        return (null, null);

                    string path = Path.Combine(directory, CacheFileName(item.Date, dimensions));
                    if (forceFromWeb || !IsCached(path, dimensions))
                    {
                        await DownloadImageAsync(item.Url, directory, path, dimensions, CancellationToken.None)
                            .ConfigureAwait(false);
                    }
                    return (path, item.Copyright);
                }
                catch (Exception ex) when (allowOfflineCache && !forceFromWeb)
                {
                    CoreEngine.Current.Logger.Warn(ex, "获取 Bing 图片失败，尝试读取本地缓存");
                    string cached = FindCachedImage(directory, date ?? DateTime.Today, dimensions);
                    if (cached != null)
                        return (cached, null);

                    throw;
                }
            }
            finally
            {
                DownloadLock.Release();
            }
        }

        private static string FindCachedImage(string directory, DateTime date, (int width, int height) dimensions)
        {
            string path = Path.Combine(directory, CacheFileName(date, dimensions));
            if (IsCached(path, dimensions))
                return path;

            string legacyFileName = $"bing{date.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}.jpg";
            string legacyPath = Path.Combine(directory, legacyFileName);
            if (IsCached(legacyPath, dimensions))
                return legacyPath;

            if (string.IsNullOrEmpty(CoreEngine.Current.AppSetting.GetConfiguredImagePath()))
            {
                string previousInstallPath = Path.Combine(CoreEngine.Current.AppRootDirection, "Image", legacyFileName);
                if (IsCached(previousInstallPath, dimensions))
                    return previousInstallPath;
            }

            return null;
        }

        private static async Task DownloadImageAsync(Uri source, string directory, string path,
            (int width, int height) dimensions, CancellationToken cancellationToken)
        {
            byte[] bytes;
            using (var response = await Client.GetAsync(source, cancellationToken).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                bytes = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
            }
            cancellationToken.ThrowIfCancellationRequested();
            WriteImage(bytes, directory, path, dimensions, cancellationToken);
        }

        /// <summary>
        /// 把下载好的图片按所需尺寸写入缓存文件。
        /// </summary>
        private static void WriteImage(byte[] bytes, string directory, string path,
            (int width, int height) dimensions, CancellationToken cancellationToken)
        {
            Directory.CreateDirectory(directory);
            string tempPath = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var stream = new MemoryStream(bytes))
                using (var image = Image.FromStream(stream, false, true))
                {
                    if (image.RawFormat.Guid == ImageFormat.Jpeg.Guid
                        && image.Width == dimensions.width && image.Height == dimensions.height)
                    {
                        File.WriteAllBytes(tempPath, bytes);
                    }
                    else
                    {
                        SaveImage(image, tempPath, dimensions);
                    }
                }

                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    if (File.Exists(path))
                        File.Replace(tempPath, path, null);
                    else
                        File.Move(tempPath, path);
                }
                catch (IOException) when (IsCached(path, dimensions))
                {
                    // 主程序和开机助手可能同时缓存同一张图片。
                }
            }
            finally
            {
                File.Delete(tempPath);
            }
        }

        private static void SaveImage(Image source, string path, (int width, int height) dimensions)
        {
            if (source.Width == dimensions.width && source.Height == dimensions.height)
            {
                source.Save(path, ImageFormat.Jpeg);
                return;
            }

            double scale = Math.Max((double)dimensions.width / source.Width, (double)dimensions.height / source.Height);
            int width = (int)Math.Ceiling(source.Width * scale);
            int height = (int)Math.Ceiling(source.Height * scale);
            using (var resized = new Bitmap(dimensions.width, dimensions.height))
            using (var graphics = Graphics.FromImage(resized))
            {
                graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(source, (dimensions.width - width) / 2, (dimensions.height - height) / 2, width, height);
                resized.Save(path, ImageFormat.Jpeg);
            }
        }

        private static bool IsCached(string path, (int width, int height) dimensions)
        {
            if (!File.Exists(path))
                return false;

            try
            {
                using (var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
                using (var image = Image.FromStream(stream, false, true))
                    return image.Width == dimensions.width && image.Height == dimensions.height;
            }
            catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is ExternalException)
            {
                return false;
            }
        }

        private static Bitmap ReadBitmap(string path)
        {
            using (var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
            using (var picture = Image.FromStream(stream, false, true))
                return new Bitmap(picture);
        }

        internal static IReadOnlyList<BingImage> ParseArchive(string json)
        {
            var images = JObject.Parse(json)["images"] as JArray;
            var results = new List<BingImage>();
            if (images == null)
                return results;

            foreach (var item in images.OfType<JObject>())
            {
                var url = ReadString(item, "url");
                if (!DateTime.TryParseExact(ReadString(item, "startdate"), "yyyyMMdd", CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out DateTime date)
                    || string.IsNullOrWhiteSpace(url)
                    || !Uri.TryCreate(BingImageHost, url, out Uri imageUri)
                    || imageUri.Scheme != Uri.UriSchemeHttps
                    || !string.Equals(imageUri.Host, BingImageHost.Host, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                results.Add(new BingImage(date, imageUri, ReadString(item, "copyright") ?? ""));
            }
            return results.OrderByDescending(image => image.Date).ToArray();
        }

        private static string ReadString(JObject item, string key)
        {
            var value = item[key];
            return value?.Type == JTokenType.String ? value.Value<string>() : null;
        }

        internal static string CacheFileName(DateTime date, (int width, int height) dimensions)
        {
            return $"bing{date.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}_{dimensions.width}x{dimensions.height}.jpg";
        }

        internal static string AlbumCacheFileName(WallpaperAlbum.Photo photo, (int width, int height) dimensions)
        {
            using (var hash = SHA256.Create())
            {
                var bytes = hash.ComputeHash(Encoding.UTF8.GetBytes(photo.CacheKey));
                var key = BitConverter.ToString(bytes, 0, 12).Replace("-", "").ToLowerInvariant();
                var fileName = Path.GetFileNameWithoutExtension(CacheFileName(photo.Date, dimensions));
                return $"{fileName}_{key}.jpg";
            }
        }

        private static (int width, int height) GetDimensions(ImageSizeType size)
        {
            switch (size)
            {
                case ImageSizeType._720p:
                    return (1366, 768);
                case ImageSizeType._1200p:
                    return (1920, 1200);
                default:
                    return (1920, 1080);
            }
        }

        internal sealed class BingImage
        {
            public BingImage(DateTime date, Uri url, string copyright)
            {
                Date = date;
                Url = url;
                Copyright = copyright;
            }

            public DateTime Date { get; }
            public Uri Url { get; }
            public string Copyright { get; }
        }

        private static void ApplyWallpaper(string path)
        {
            if (!SystemParametersInfo(20, 0, path, 3))
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SystemParametersInfo(uint action, uint param, string path, uint flags);
    }
}
