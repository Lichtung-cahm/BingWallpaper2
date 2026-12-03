using BingWallpaper.Core.Model;
using BingWallpaper.Core.Utilities;
using System;
using System.Collections.ObjectModel;
using System.Drawing;
using System.Threading.Tasks;

namespace BingWallpaper.Core
{
    /// <summary>
    /// 核心引擎
    /// </summary>
    public class CoreEngine
    {
        #region 单例模式
        private static object _lockObj = new object();
        private static CoreEngine _current;
        /// <summary>
        /// 单例模式
        /// </summary>
        public static CoreEngine Current
        {
            get
            {
                lock (_lockObj)
                {
                    if (_current == null)
                    {
                        _current = new CoreEngine();
                    }
                    return _current;
                }
            }
        }

        #endregion

        #region 私有方法
        private CoreEngine()
        {
            initList();
        }

        private void initList()
        {
            ImageSizeList.Add(new ImageSizeModel("1920*1200", ImageSizeType._1200p));
            ImageSizeList.Add(new ImageSizeModel("1920*1080", ImageSizeType._1080p));
            ImageSizeList.Add(new ImageSizeModel("1366*768", ImageSizeType._720p));

            WallpaperStyleList.Add(new WallpaperStyleModel("填充", WallpaperModeType.Full));
            WallpaperStyleList.Add(new WallpaperStyleModel("适应", WallpaperModeType.Adapt));
            WallpaperStyleList.Add(new WallpaperStyleModel("拉伸", WallpaperModeType.Stretch));
            WallpaperStyleList.Add(new WallpaperStyleModel("平铺", WallpaperModeType.Tiling));
            WallpaperStyleList.Add(new WallpaperStyleModel("居中", WallpaperModeType.Center));
            WallpaperStyleList.Add(new WallpaperStyleModel("跨区", WallpaperModeType.Span));
        }
        #endregion

        /// <summary>
        /// 图片尺寸列表
        /// </summary>
        public ObservableCollection<ImageSizeModel> ImageSizeList { get; set; } = new ObservableCollection<ImageSizeModel>();
        /// <summary>
        /// 壁纸类型列表
        /// </summary>
        public ObservableCollection<WallpaperStyleModel> WallpaperStyleList { get; set; } = new ObservableCollection<WallpaperStyleModel>();
        /// <summary>
        /// 应用设置
        /// </summary>
        //public AppSettingOperation AppSetting { get; private set; } = new AppSettingOperation();
        public NewAppSettingOperation AppSetting { get; private set; } = new NewAppSettingOperation();
        /// <summary>
        /// 程序根目录
        /// </summary>
        public string AppRootDirection { get; set; } = AppDomain.CurrentDomain.BaseDirectory;
        /// <summary>
        /// 日志管理器
        /// </summary>
        public readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
        private readonly WallpaperManager wallpaperManager = new WallpaperManager();

        public WallpaperControls WallpaperControls { get; } = new WallpaperControls(NewAppSettingOperation.UserDataDirectory);

        public async Task<bool> SetWallpaperAsync(bool forceFromWeb = false)
        {
            return await wallpaperManager.SetWallpaperAsync(forceFromWeb, null, automatic: false)
                .ConfigureAwait(false) == true;
        }

        public Task<bool?> SetAutomaticWallpaperAsync(DateTime? requiredDate = null)
        {
            return wallpaperManager.SetWallpaperAsync(false, requiredDate, automatic: true);
        }

        public Task<(Bitmap image, string copyright)> GetWallpaperImageAsync(bool forceFromWeb = false)
        {
            return wallpaperManager.GetWallpaperImageAsync(forceFromWeb);
        }

        public Task<(bool success, string message)> DownloadWallpaperImageAsync(DateTime date)
        {
            return wallpaperManager.DownloadWallpaperImageAsync(date);
        }
    }
}
