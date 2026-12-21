using BingWallpaper.Core;
using Microsoft.Win32;
using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace BingWallpaper
{
    public partial class AlbumWindow : Window
    {
        private readonly WallpaperAlbum album = new WallpaperAlbum();
        private CancellationTokenSource loading;
        private CancellationTokenSource previewing;
        private CancellationTokenSource applying;
        private CancellationTokenSource saving;
        private DateTime? viewDate;
        private bool settingDate;

        public AlbumWindow()
        {
            InitializeComponent();
            JumpDate.DisplayDateStart = WallpaperAlbum.EarliestDate;
            JumpDate.DisplayDateEnd = DateTime.Today;
            Loaded += AlbumWindow_Loaded;
        }

        private async void AlbumWindow_Loaded(object sender, RoutedEventArgs e)
        {
            Loaded -= AlbumWindow_Loaded;
            await ReloadAsync();
        }

        private async void Reload_Click(object sender, RoutedEventArgs e)
        {
            await ReloadAsync();
        }

        private async void JumpDate_SelectedDateChanged(object sender, SelectionChangedEventArgs e)
        {
            e.Handled = true;
            if (settingDate)
                return;

            var date = JumpDate.SelectedDate?.Date;
            if (date > DateTime.Today)
            {
                SetPickerDate(DateTime.Today);
                date = DateTime.Today;
            }
            viewDate = date;
            await ReloadAsync();
        }

        private async void BackToRecent_Click(object sender, RoutedEventArgs e)
        {
            SetPickerDate(null);
            viewDate = null;
            await ReloadAsync();
        }

        private void SetPickerDate(DateTime? date)
        {
            settingDate = true;
            try
            {
                JumpDate.SelectedDate = date;
            }
            finally
            {
                settingDate = false;
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            loading?.Cancel();
            previewing?.Cancel();
            applying?.Cancel();
            saving?.Cancel();
            base.OnClosed(e);
        }

        private async Task ReloadAsync()
        {
            loading?.Cancel();
            var request = new CancellationTokenSource();
            loading = request;
            var token = request.Token;
            var date = viewDate;
            PhotoList.ItemsSource = null;
            RangeTitle.Text = date == null
                ? "最近 30 天"
                : $"{date:yyyy 年 M 月 d 日}及之前 {WallpaperAlbum.DateViewDays - 1} 天";
            BackToRecentButton.Visibility = date == null ? Visibility.Collapsed : Visibility.Visible;
            AlbumStatus.Text = "正在读取壁纸日期…";
            AlbumProgress.Visibility = Visibility.Visible;

            try
            {
                var photos = date == null
                    ? await album.GetRecentAsync(token)
                    : await album.GetDaysEndingAtAsync(date.Value, token);
                token.ThrowIfCancellationRequested();
                var tiles = photos.Select(photo => new PhotoTile(photo)).ToArray();
                PhotoList.ItemsSource = tiles;
                if (tiles.Length == 0)
                {
                    AlbumStatus.Text = date == null
                        ? "暂时无法加载相册。请检查网络后刷新。"
                        : $"没有找到 {date:yyyy-MM-dd} 前后的壁纸。日期可能早于存档，或者网络有问题。";
                    return;
                }

                int expected = date == null ? WallpaperAlbum.Days : WallpaperAlbum.DateViewDays;
                AlbumStatus.Text = tiles.Length == expected
                    ? $"{photos.Last().Date:yyyy-MM-dd} 至 {photos[0].Date:yyyy-MM-dd} · {tiles.Length} 张"
                    : $"已找到 {tiles.Length} 张壁纸，部分日期暂时缺图";

                int selected = date == null ? 0 : Array.FindIndex(tiles, tile => tile.Date == date.Value);
                if (selected < 0)
                {
                    selected = 0;
                    AlbumStatus.Text = $"存档里没有 {date:yyyy-MM-dd} 的壁纸，已显示附近的日期";
                }
                PhotoList.SelectedIndex = selected;

                using (var limit = new SemaphoreSlim(4))
                    await Task.WhenAll(tiles.Select(tile => LoadThumbnailAsync(tile, limit, token)));
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                CoreEngine.Current.Logger.Error(ex, "加载壁纸相册失败");
                if (!token.IsCancellationRequested)
                    AlbumStatus.Text = "加载相册失败，请稍后刷新。";
            }
            finally
            {
                if (loading == request)
                {
                    loading = null;
                    AlbumProgress.Visibility = Visibility.Hidden;
                }
                request.Dispose();
            }
        }

        private async Task LoadThumbnailAsync(PhotoTile tile, SemaphoreSlim limit, CancellationToken token)
        {
            await limit.WaitAsync(token);
            try
            {
                var thumbnail = await LoadImageAsync(tile.Photo, thumbnail: true, token: token);
                if (!token.IsCancellationRequested)
                    tile.SetThumbnail(thumbnail);
            }
            catch (Exception ex) when (!token.IsCancellationRequested)
            {
                CoreEngine.Current.Logger.Debug(ex, $"加载相册缩略图失败 {tile.Date:yyyy-MM-dd}");
            }
            finally
            {
                limit.Release();
            }
        }

        private async void PhotoList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            previewing?.Cancel();
            PreviewImage.Source = null;
            PreviewDetails.Visibility = Visibility.Collapsed;
            PreviewTitle.Text = "";
            PreviewCredit.Text = "";
            if (applying == null && saving == null)
                ApplyStatus.Text = "";

            ApplyWallpaperButton.IsEnabled = false;
            SaveImageButton.IsEnabled = false;
            if (!(PhotoList.SelectedItem is PhotoTile tile))
            {
                PreviewStatus.Text = "选择日期查看壁纸";
                return;
            }

            var photo = tile.Photo;
            PreviewDate.Text = $"{photo.Date:yyyy 年 M 月 d 日}";
            bool hasTitle = !string.IsNullOrWhiteSpace(photo.Title);
            PreviewTitle.Text = (hasTitle ? photo.Title : photo.Credit) ?? "";
            PreviewTitle.Visibility = PreviewTitle.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            PreviewCredit.Text = hasTitle ? photo.Credit ?? "" : "";
            PreviewCredit.Visibility = PreviewCredit.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            PreviewDetails.Visibility = Visibility.Visible;
            ApplyWallpaperButton.IsEnabled = applying == null;
            SaveImageButton.IsEnabled = saving == null;
            PreviewStatus.Text = "正在加载大图…";
            var request = new CancellationTokenSource();
            previewing = request;
            var token = request.Token;

            try
            {
                var image = await LoadImageAsync(photo, thumbnail: false, token: token);
                if (!token.IsCancellationRequested)
                {
                    PreviewImage.Source = image;
                    PreviewStatus.Text = "";
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                CoreEngine.Current.Logger.Warn(ex, $"加载相册预览失败 {photo.Date:yyyy-MM-dd}");
                if (!token.IsCancellationRequested)
                    PreviewStatus.Text = "这张图片暂时无法查看。";
            }
            finally
            {
                if (previewing == request)
                    previewing = null;
                request.Dispose();
            }
        }

        private async void ApplyWallpaper_Click(object sender, RoutedEventArgs e)
        {
            if (applying != null || !(PhotoList.SelectedItem is PhotoTile tile))
                return;

            var request = new CancellationTokenSource();
            applying = request;
            var token = request.Token;
            var date = tile.Date.ToString("M 月 d 日");
            ApplyWallpaperButton.IsEnabled = false;
            ApplyWallpaperLabel.Text = "正在设置…";
            ApplyStatus.Text = $"正在应用 {date}的图片";

            try
            {
                bool success = await album.SetAsWallpaperAsync(tile.Photo, token);
                if (!token.IsCancellationRequested)
                {
                    ApplyStatus.Text = success
                        ? $"已将 {date}的图片设为壁纸"
                        : $"未能设置 {date}的壁纸，请重试。";
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
            }
            finally
            {
                applying = null;
                if (!token.IsCancellationRequested)
                {
                    ApplyWallpaperLabel.Text = "设为壁纸";
                    ApplyWallpaperButton.IsEnabled = PhotoList.SelectedItem is PhotoTile;
                }
                request.Dispose();
            }
        }

        private async void SaveImage_Click(object sender, RoutedEventArgs e)
        {
            if (saving != null || !(PhotoList.SelectedItem is PhotoTile tile))
                return;

            var dialog = new SaveFileDialog
            {
                Title = "保存壁纸",
                FileName = WallpaperAlbum.GetSuggestedFileName(tile.Photo),
                DefaultExt = ".jpg",
                Filter = "JPEG 图片 (*.jpg)|*.jpg",
                AddExtension = true,
                OverwritePrompt = true,
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
            };
            if (dialog.ShowDialog(this) != true)
                return;

            var request = new CancellationTokenSource();
            saving = request;
            var token = request.Token;
            var date = tile.Date.ToString("M 月 d 日");
            var path = dialog.FileName;
            SaveImageButton.IsEnabled = false;
            SaveImageLabel.Text = "正在保存…";
            ApplyStatus.Text = $"正在保存 {date}的图片";

            try
            {
                await album.SaveImageAsync(tile.Photo, path, token);
                if (!token.IsCancellationRequested)
                    ApplyStatus.Text = $"已保存到 {path}";
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                CoreEngine.Current.Logger.Error(ex, $"保存相册图片失败 {tile.Date:yyyy-MM-dd}");
                if (!token.IsCancellationRequested)
                {
                    ApplyStatus.Text = ex is UnauthorizedAccessException
                        ? "没有权限写入这个位置，请换一个文件夹。"
                        : ex is IOException
                            ? "无法写入文件，可能被占用或磁盘已满。"
                            : $"未能保存 {date}的图片，请检查网络后重试。";
                }
            }
            finally
            {
                saving = null;
                if (!token.IsCancellationRequested)
                {
                    SaveImageLabel.Text = "保存图片";
                    SaveImageButton.IsEnabled = PhotoList.SelectedItem is PhotoTile;
                }
                request.Dispose();
            }
        }

        private async Task<BitmapImage> LoadImageAsync(WallpaperAlbum.Photo photo, bool thumbnail,
            CancellationToken token)
        {
            var bytes = await album.GetImageAsync(photo, thumbnail, token).ConfigureAwait(false);
            return await Task.Run(() =>
            {
                using (var stream = new MemoryStream(bytes))
                {
                    var image = new BitmapImage();
                    image.BeginInit();
                    image.CacheOption = BitmapCacheOption.OnLoad;
                    image.DecodePixelWidth = thumbnail ? 320 : 1600;
                    image.StreamSource = stream;
                    image.EndInit();
                    image.Freeze();
                    return image;
                }
            }, token).ConfigureAwait(false);
        }

        private sealed class PhotoTile : INotifyPropertyChanged
        {
            public PhotoTile(WallpaperAlbum.Photo photo) => Photo = photo;

            public WallpaperAlbum.Photo Photo { get; }
            public DateTime Date => Photo.Date;
            public BitmapImage Thumbnail { get; private set; }

            public event PropertyChangedEventHandler PropertyChanged;

            public void SetThumbnail(BitmapImage image)
            {
                Thumbnail = image;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Thumbnail)));
            }
        }
    }
}
