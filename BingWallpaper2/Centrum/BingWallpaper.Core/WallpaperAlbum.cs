using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace BingWallpaper.Core
{
    public sealed class WallpaperAlbum
    {
        public const int Days = 30;

        /// <summary>按日期查看时，列表显示所选日期及之前的天数。</summary>
        public const int DateViewDays = 7;

        /// <summary>存档能选的最早日期。更早的月份没有数据，选了会提示没有图片。</summary>
        public static readonly DateTime EarliestDate = new DateTime(2009, 6, 1);

        /// <summary>
        /// 超过这个时间的 Bing 原图链接会被 Bing 换成同一张占位图，只能用存档保存的图片。
        /// </summary>
        private static readonly TimeSpan BingImageLifetime = TimeSpan.FromDays(365 * 2);

        private const long MaxImageBytes = 40 * 1024 * 1024;
        private const string ArchiveHost = "bing.npanuhin.me";

        private static readonly Uri ImageHost = new Uri("https://www.bing.com");
        private static readonly HttpClient Client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            Timeout = TimeSpan.FromSeconds(12),
            MaxResponseContentBufferSize = 8 * 1024 * 1024
        };
        // 存档图片可能跳转到存储服务，所以允许跳转，但下载前会检查最终地址仍是 https。
        private static readonly HttpClient ArchiveClient = new HttpClient(new HttpClientHandler { AllowAutoRedirect = true })
        {
            Timeout = TimeSpan.FromSeconds(20)
        };
        private static readonly Regex ImageId = new Regex(
            @"\AOHR\.[A-Za-z0-9._-]+(?=_(?:UHD|[0-9]+x[0-9]+)\.jpg\z)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>
        /// 最近 30 天的壁纸。今天的图还没出来时从昨天算起。
        /// </summary>
        public async Task<IReadOnlyList<Photo>> GetRecentAsync(CancellationToken cancellationToken)
        {
            var today = DateTime.Today;
            var photos = await LoadAsync(today.AddDays(-Days), today, cancellationToken).ConfigureAwait(false);
            return MergeRecent(photos.recent, photos.history, today);
        }

        /// <summary>
        /// 所选日期及之前 <see cref="DateViewDays"/> 天的壁纸，新的在前。
        /// </summary>
        public async Task<IReadOnlyList<Photo>> GetDaysEndingAtAsync(DateTime date, CancellationToken cancellationToken)
        {
            var end = date.Date;
            if (end > DateTime.Today)
                end = DateTime.Today;
            var start = end.AddDays(-(DateViewDays - 1));
            var photos = await LoadAsync(start, end, cancellationToken).ConfigureAwait(false);
            return MergeRange(photos.recent.Concat(photos.history), end, DateViewDays);
        }

        private static async Task<(IReadOnlyList<Photo> recent, IEnumerable<Photo> history)> LoadAsync(
            DateTime start, DateTime end, CancellationToken cancellationToken)
        {
            // Bing 官方接口只有最近 8 天，更早的日期只查存档。
            var bing = end >= DateTime.Today.AddDays(-8)
                ? TryGetMetadataAsync(WallpaperManager.ArchiveUrl, ParseBing, cancellationToken)
                : Task.FromResult<IReadOnlyList<Photo>>(Array.Empty<Photo>());
            var archive = new List<Task<IReadOnlyList<Photo>>>();
            var firstMonth = new DateTime(start.Year, start.Month, 1);

            for (var month = firstMonth; month <= end; month = month.AddMonths(1))
            {
                var monthKey = month.ToString("yyyy.MM", CultureInfo.InvariantCulture);
                archive.Add(TryGetMetadataAsync(
                    $"https://{ArchiveHost}/CN-zh.{monthKey}.min.json",
                    ParseHistory, cancellationToken));
            }

            var months = await Task.WhenAll(archive).ConfigureAwait(false);
            var recent = await bing.ConfigureAwait(false);
            return (recent, months.SelectMany(month => month));
        }

        public Task<byte[]> GetImageAsync(Photo photo, bool thumbnail, CancellationToken cancellationToken)
        {
            return DownloadFirstAsync(thumbnail ? GetThumbnailSources(photo) : GetFullImageSources(photo),
                cancellationToken);
        }

        public Task<bool> SetAsWallpaperAsync(Photo photo, CancellationToken cancellationToken)
        {
            if (photo == null)
                throw new ArgumentNullException(nameof(photo));

            return WallpaperManager.SetAlbumWallpaperAsync(photo, cancellationToken);
        }

        /// <summary>
        /// 把图片保存到用户选择的位置。优先保存 UHD 原图，拿不到时退回 1920x1080 或存档图片。
        /// </summary>
        public async Task SaveImageAsync(Photo photo, string path, CancellationToken cancellationToken)
        {
            if (photo == null)
                throw new ArgumentNullException(nameof(photo));
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("保存路径不能为空", nameof(path));

            var bytes = await DownloadFirstAsync(GetOriginalImageSources(photo), cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            path = Path.GetFullPath(path);
            var directory = Path.GetDirectoryName(path);
            Directory.CreateDirectory(directory);
            var tempPath = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                File.WriteAllBytes(tempPath, bytes);
                if (File.Exists(path))
                    File.Delete(path);
                File.Move(tempPath, path);
            }
            finally
            {
                if (File.Exists(tempPath))
                    File.Delete(tempPath);
            }
        }

        /// <summary>
        /// 保存对话框里默认的文件名，例如“必应壁纸_2026-11-05_晚霞.jpg”。
        /// </summary>
        public static string GetSuggestedFileName(Photo photo)
        {
            if (photo == null)
                throw new ArgumentNullException(nameof(photo));

            var name = $"必应壁纸_{photo.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";
            var title = new string((photo.Title ?? "")
                .Where(c => !Path.GetInvalidFileNameChars().Contains(c) && !char.IsControl(c))
                .ToArray()).Trim().TrimEnd('.');
            if (title.Length > 40)
                title = title.Substring(0, 40).Trim();
            return title.Length > 0 ? $"{name}_{title}.jpg" : $"{name}.jpg";
        }

        #region 图片来源

        internal static IReadOnlyList<Uri> GetThumbnailSources(Photo photo)
        {
            return BuildSources(photo, "400x240");
        }

        internal static IReadOnlyList<Uri> GetFullImageSources(Photo photo)
        {
            return BuildSources(photo, "1920x1080");
        }

        internal static IReadOnlyList<Uri> GetOriginalImageSources(Photo photo)
        {
            return BuildSources(photo, "UHD", "1920x1080");
        }

        /// <summary>
        /// 较新的图片先用 Bing 的地址（可以按尺寸取图），再用存档兜底；
        /// 较旧的图片 Bing 只会给占位图，只用存档。
        /// </summary>
        private static IReadOnlyList<Uri> BuildSources(Photo photo, params string[] bingSizes)
        {
            if (photo == null)
                throw new ArgumentNullException(nameof(photo));

            var sources = new List<Uri>();
            if (UsesBingImage(photo, DateTime.Today))
                sources.AddRange(bingSizes.Select(size => GetBingImageUri(photo.ImageKey, size)));
            if (photo.ArchiveImage != null)
                sources.Add(photo.ArchiveImage);
            return sources;
        }

        internal static bool UsesBingImage(Photo photo, DateTime today)
        {
            return photo.ImageKey != null && today - photo.Date < BingImageLifetime;
        }

        internal static Uri GetImageUri(Photo photo, bool thumbnail)
        {
            return GetBingImageUri(photo.ImageKey, thumbnail ? "400x240" : "1920x1080");
        }

        internal static Uri GetOriginalImageUri(Photo photo)
        {
            return GetBingImageUri(photo.ImageKey, "UHD");
        }

        private static Uri GetBingImageUri(string imageKey, string size)
        {
            if (imageKey == null)
                throw new ArgumentNullException(nameof(imageKey));

            var id = Uri.EscapeDataString($"{imageKey}_{size}.jpg");
            return new Uri(ImageHost, $"/th?id={id}");
        }

        internal static Uri GetArchiveImageUri(DateTime date)
        {
            return new Uri($"https://{ArchiveHost}/CN/zh/{date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.jpg");
        }

        #endregion

        #region 下载

        /// <summary>
        /// 依次尝试每个地址，返回第一个成功下载的 JPEG。
        /// </summary>
        internal static async Task<byte[]> DownloadFirstAsync(IReadOnlyList<Uri> sources, CancellationToken cancellationToken)
        {
            Exception failure = null;
            foreach (var source in sources)
            {
                try
                {
                    return await DownloadAsync(source, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception ex) when (!cancellationToken.IsCancellationRequested
                    && (ex is HttpRequestException || ex is TaskCanceledException || ex is InvalidDataException))
                {
                    failure = ex;
                    CoreEngine.Current.Logger.Debug(ex, $"下载相册图片失败 {source}");
                }
            }

            throw new HttpRequestException("无法下载这张图片", failure);
        }

        private static async Task<byte[]> DownloadAsync(Uri source, CancellationToken cancellationToken)
        {
            var client = source.Host == ArchiveHost ? ArchiveClient : Client;
            using (var response = await client.GetAsync(source, HttpCompletionOption.ResponseHeadersRead,
                cancellationToken).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                if (response.RequestMessage?.RequestUri?.Scheme != Uri.UriSchemeHttps)
                    throw new InvalidDataException("图片地址跳转到了不安全的链接");
                if (response.Content.Headers.ContentLength > MaxImageBytes)
                    throw new InvalidDataException("图片过大");

                using (var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                using (var output = new MemoryStream())
                {
                    var buffer = new byte[81920];
                    int read;
                    while ((read = await input.ReadAsync(buffer, 0, buffer.Length, cancellationToken)
                        .ConfigureAwait(false)) > 0)
                    {
                        if (output.Length + read > MaxImageBytes)
                            throw new InvalidDataException("图片过大");
                        output.Write(buffer, 0, read);
                    }

                    var bytes = output.ToArray();
                    if (bytes.Length < 2 || bytes[0] != 0xFF || bytes[1] != 0xD8)
                        throw new InvalidDataException("返回的不是 JPEG 图片");
                    return bytes;
                }
            }
        }

        #endregion

        #region 解析与合并

        private static async Task<IReadOnlyList<Photo>> TryGetMetadataAsync(
            string url, Func<string, IReadOnlyList<Photo>> parse, CancellationToken cancellationToken)
        {
            try
            {
                using (var response = await Client.GetAsync(url, cancellationToken).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();
                    return parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
                }
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested
                && (ex is HttpRequestException || ex is TaskCanceledException || ex is JsonException))
            {
                CoreEngine.Current.Logger.Warn(ex, $"读取相册数据失败 {url}");
                return Array.Empty<Photo>();
            }
        }

        private static IReadOnlyList<Photo> ParseBing(string json)
        {
            return WallpaperManager.ParseArchive(json)
                .Select(image => CreatePhoto(image.Date, image.Url.AbsoluteUri, null, image.Copyright, requireBing: true))
                .Where(photo => photo != null)
                .ToArray();
        }

        internal static IReadOnlyList<Photo> ParseHistory(string json)
        {
            var photos = new List<Photo>();
            foreach (var item in JArray.Parse(json).OfType<JObject>())
            {
                if (!DateTime.TryParseExact(GetString(item, "date"), "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out DateTime date))
                    continue;

                var photo = CreatePhoto(date, GetString(item, "bing_url"), GetString(item, "title"),
                    GetString(item, "copyright"), requireBing: false);
                if (photo != null)
                    photos.Add(photo);
            }

            // 存档里较旧的条目会共用同一个占位 Bing 链接，这种链接不能用来区分图片。
            var shared = new HashSet<string>(photos.Where(photo => photo.ImageKey != null)
                .GroupBy(photo => photo.ImageKey).Where(group => group.Count() > 1).Select(group => group.Key));
            return photos
                .Select(photo => shared.Contains(photo.ImageKey ?? "") ? photo.WithoutBingImage() : photo)
                .ToArray();
        }

        internal static IReadOnlyList<Photo> MergeRecent(
            IEnumerable<Photo> recent, IEnumerable<Photo> history, DateTime today)
        {
            var all = recent.Concat(history).ToArray();
            var end = all.Any(photo => photo.Date == today.Date) ? today.Date : today.Date.AddDays(-1);
            return MergeRange(all, end, Days);
        }

        /// <summary>
        /// 取 end 往前 days 天内每天一张图，同一天先出现的优先（Bing 官方数据排在前面）。
        /// </summary>
        internal static IReadOnlyList<Photo> MergeRange(IEnumerable<Photo> photos, DateTime end, int days)
        {
            var byDate = photos.ToLookup(photo => photo.Date);
            return Enumerable.Range(0, days)
                .SelectMany(offset => byDate[end.Date.AddDays(-offset)].Take(1))
                .ToArray();
        }

        private static Photo CreatePhoto(DateTime date, string address, string title, string credit, bool requireBing)
        {
            var key = ParseImageKey(address);
            if (key == null && requireBing)
                return null;

            return new Photo(date, key, title, credit, GetArchiveImageUri(date));
        }

        private static string ParseImageKey(string address)
        {
            if (string.IsNullOrWhiteSpace(address) || !Uri.TryCreate(ImageHost, address, out Uri url)
                || url.Scheme != Uri.UriSchemeHttps || !url.IsDefaultPort
                || (url.Host != "bing.com" && url.Host != "www.bing.com" && url.Host != "cn.bing.com")
                || url.AbsolutePath != "/th")
                return null;

            var id = url.Query.TrimStart('?').Split('&')
                .FirstOrDefault(part => part.StartsWith("id=", StringComparison.OrdinalIgnoreCase));
            if (id == null)
                return null;

            var key = ImageId.Match(Uri.UnescapeDataString(id.Substring(3)));
            return key.Success ? key.Value : null;
        }

        private static string GetString(JObject item, string name)
        {
            var value = item[name];
            return value?.Type == JTokenType.String ? value.Value<string>() : null;
        }

        #endregion

        public sealed class Photo
        {
            internal Photo(DateTime date, string imageKey, string title, string credit, Uri archiveImage = null)
            {
                Date = date.Date;
                ImageKey = imageKey;
                Title = title;
                Credit = credit;
                ArchiveImage = archiveImage;
            }

            public DateTime Date { get; }
            public string Title { get; }
            public string Credit { get; }

            /// <summary>Bing 图片编号，没有可用的 Bing 链接时为空。</summary>
            internal string ImageKey { get; }

            /// <summary>存档保存的图片地址。</summary>
            internal Uri ArchiveImage { get; }

            /// <summary>区分同一天不同图片的缓存键。</summary>
            internal string CacheKey => ImageKey ?? ArchiveImage?.AbsoluteUri ?? Date.ToString("yyyyMMdd", CultureInfo.InvariantCulture);

            internal Photo WithoutBingImage() => new Photo(Date, null, Title, Credit, ArchiveImage);
        }
    }
}
