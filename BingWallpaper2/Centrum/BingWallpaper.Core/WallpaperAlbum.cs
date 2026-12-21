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
        private const long MaxSavedImageBytes = 40 * 1024 * 1024;

        private static readonly Uri ImageHost = new Uri("https://www.bing.com");
        private static readonly HttpClient Client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            Timeout = TimeSpan.FromSeconds(12),
            MaxResponseContentBufferSize = 8 * 1024 * 1024
        };
        private static readonly Regex ImageId = new Regex(
            @"\AOHR\.[A-Za-z0-9._-]+(?=_(?:UHD|[0-9]+x[0-9]+)\.jpg\z)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public async Task<IReadOnlyList<Photo>> GetRecentAsync(CancellationToken cancellationToken)
        {
            var today = DateTime.Today;
            var earliest = today.AddDays(-Days);
            var firstMonth = new DateTime(earliest.Year, earliest.Month, 1);
            var bing = TryGetMetadataAsync(WallpaperManager.ArchiveUrl, ParseBing, cancellationToken);
            var archive = new List<Task<IReadOnlyList<Photo>>>();

            for (var month = firstMonth; month <= today; month = month.AddMonths(1))
            {
                var monthKey = month.ToString("yyyy.MM", CultureInfo.InvariantCulture);
                archive.Add(TryGetMetadataAsync(
                    $"https://bing.npanuhin.me/CN-zh.{monthKey}.min.json",
                    ParseHistory, cancellationToken));
            }

            var months = await Task.WhenAll(archive).ConfigureAwait(false);
            var recent = await bing.ConfigureAwait(false);
            return MergeRecent(recent, months.SelectMany(month => month), today);
        }

        public async Task<byte[]> GetImageAsync(Photo photo, bool thumbnail, CancellationToken cancellationToken)
        {
            using (var response = await Client.GetAsync(GetImageUri(photo, thumbnail), cancellationToken)
                .ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                return await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
            }
        }

        public Task<bool> SetAsWallpaperAsync(Photo photo, CancellationToken cancellationToken)
        {
            if (photo == null)
                throw new ArgumentNullException(nameof(photo));

            return WallpaperManager.SetAlbumWallpaperAsync(photo, cancellationToken);
        }

        /// <summary>
        /// 把图片保存到用户选择的位置。优先保存 UHD 原图，拿不到时退回 1920x1080。
        /// </summary>
        public async Task SaveImageAsync(Photo photo, string path, CancellationToken cancellationToken)
        {
            if (photo == null)
                throw new ArgumentNullException(nameof(photo));
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("保存路径不能为空", nameof(path));

            path = Path.GetFullPath(path);
            var directory = Path.GetDirectoryName(path);
            Directory.CreateDirectory(directory);
            var tempPath = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                Exception failure = null;
                foreach (var source in new[] { GetOriginalImageUri(photo), GetImageUri(photo, thumbnail: false) })
                {
                    try
                    {
                        await DownloadToFileAsync(source, tempPath, cancellationToken).ConfigureAwait(false);
                        failure = null;
                        break;
                    }
                    catch (Exception ex) when (!cancellationToken.IsCancellationRequested
                        && (ex is HttpRequestException || ex is TaskCanceledException || ex is InvalidDataException))
                    {
                        failure = ex;
                        CoreEngine.Current.Logger.Warn(ex, $"下载相册原图失败 {photo.Date:yyyy-MM-dd} {source.Query}");
                    }
                }

                if (failure != null)
                    throw new HttpRequestException("无法从 Bing 下载这张图片", failure);

                cancellationToken.ThrowIfCancellationRequested();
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

        internal static Uri GetImageUri(Photo photo, bool thumbnail)
        {
            return BuildImageUri(photo, thumbnail ? "400x240" : "1920x1080");
        }

        internal static Uri GetOriginalImageUri(Photo photo)
        {
            return BuildImageUri(photo, "UHD");
        }

        private static Uri BuildImageUri(Photo photo, string size)
        {
            if (photo == null)
                throw new ArgumentNullException(nameof(photo));

            var id = Uri.EscapeDataString($"{photo.ImageKey}_{size}.jpg");
            return new Uri(ImageHost, $"/th?id={id}");
        }

        private static async Task DownloadToFileAsync(Uri source, string path, CancellationToken cancellationToken)
        {
            using (var response = await Client.GetAsync(source, HttpCompletionOption.ResponseHeadersRead,
                cancellationToken).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                var mediaType = response.Content.Headers.ContentType?.MediaType;
                if (mediaType == null || !mediaType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException($"Bing 返回的不是图片：{mediaType}");
                if (response.Content.Headers.ContentLength > MaxSavedImageBytes)
                    throw new InvalidDataException("图片过大");

                using (var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                using (var output = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
                {
                    var buffer = new byte[81920];
                    long total = 0;
                    int read;
                    while ((read = await input.ReadAsync(buffer, 0, buffer.Length, cancellationToken)
                        .ConfigureAwait(false)) > 0)
                    {
                        if (total == 0 && (read < 2 || buffer[0] != 0xFF || buffer[1] != 0xD8))
                            throw new InvalidDataException("Bing 返回的不是 JPEG 图片");
                        total += read;
                        if (total > MaxSavedImageBytes)
                            throw new InvalidDataException("图片过大");
                        await output.WriteAsync(buffer, 0, read, cancellationToken).ConfigureAwait(false);
                    }

                    if (total == 0)
                        throw new InvalidDataException("Bing 返回了空文件");
                }
            }
        }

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
                CoreEngine.Current.Logger.Warn(ex, $"读取相册数据失败 {new Uri(url).Host}");
                return Array.Empty<Photo>();
            }
        }

        private static IReadOnlyList<Photo> ParseBing(string json)
        {
            return WallpaperManager.ParseArchive(json)
                .Select(image => CreatePhoto(image.Date, image.Url.AbsoluteUri, null, image.Copyright))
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
                    GetString(item, "copyright"));
                if (photo != null)
                    photos.Add(photo);
            }
            return photos;
        }

        internal static IReadOnlyList<Photo> MergeRecent(
            IEnumerable<Photo> recent, IEnumerable<Photo> history, DateTime today)
        {
            var days = recent.Concat(history).ToLookup(photo => photo.Date);
            var end = days.Contains(today.Date) ? today.Date : today.Date.AddDays(-1);
            return Enumerable.Range(0, Days)
                .SelectMany(offset => days[end.AddDays(-offset)].Take(1))
                .ToArray();
        }

        private static Photo CreatePhoto(DateTime date, string address, string title, string credit)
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
            return key.Success ? new Photo(date, key.Value, title, credit) : null;
        }

        private static string GetString(JObject item, string name)
        {
            var value = item[name];
            return value?.Type == JTokenType.String ? value.Value<string>() : null;
        }

        public sealed class Photo
        {
            internal Photo(DateTime date, string imageKey, string title, string credit)
            {
                Date = date.Date;
                ImageKey = imageKey;
                Title = title;
                Credit = credit;
            }

            public DateTime Date { get; }
            public string Title { get; }
            public string Credit { get; }
            internal string ImageKey { get; }
        }
    }
}
