using BingWallpaper.Core.Model;
using System;
using System.Configuration;
using System.IO;
using System.Globalization;

namespace BingWallpaper.Core.Utilities
{
    /// <summary>
    /// 
    /// </summary>
    public class NewAppSettingOperation
    {
        private const int WALLPAPER_STYLE_FULL = 1;
        private const int WALLPAPER_STYLE_ADAPT = 2;
        private const int WALLPAPER_STYLE_STRETCH = 3;
        private const int WALLPAPER_STYLE_TILING = 4;
        private const int WALLPAPER_STYLE_CENTER = 5;
        private const int WALLPAPER_STYLE_SPAN = 6;

        private const int SIZE_1200P = 1;
        private const int SIZE_1080P = 2;
        private const int SIZE_720P = 3;

        /// <summary>
        /// 获取图片尺寸
        /// </summary>
        public ImageSizeType GetSizeMode => GetSizeType(ReadSettingInt32("WallpaperSize", 0));

        /// <summary>
        /// 设置图片尺寸
        /// </summary>
        /// <param name="type"></param>
        /// <returns></returns>
        public void SetSizeMode(ImageSizeType type) => UpdateSettings("WallpaperSize", SetSizeType(type));

        /// <summary>
        /// 获取壁纸模式
        /// </summary>
        public WallpaperModeType GetStyleMode => GetModeType(ReadSettingInt32("WallpaperStyle", 0));
        /// <summary>
        /// 设置壁纸模式
        /// </summary>
        /// <param name="type"></param>
        /// <returns></returns>
        public void SetStyleMode(WallpaperModeType type) => UpdateSettings("WallpaperStyle", SetModeType(type));

        /// <summary>
        /// 获取图片保存路径
        /// </summary>
        private static readonly object ConfigurationLock = new object();
        internal static readonly string UserDataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BingWallpaper2");
        private static readonly string UserConfigPath = Path.Combine(UserDataDirectory, "Setting.config");

        public string GetImagePath()
        {
            var configuredPath = GetConfiguredImagePath();
            return string.IsNullOrWhiteSpace(configuredPath) ? Path.Combine(UserDataDirectory, "Image") : configuredPath;
        }

        internal string GetConfiguredImagePath() => ReadSetting("ImageSavePath");
        /// <summary>
        /// 设置图片保存路径
        /// </summary>
        /// <param name="path"></param>
        public void SetImagePath(string path) => UpdateSettings("ImageSavePath", path);

        /// <summary>
        /// 设置关闭按钮是否直接关闭程序
        /// </summary>
        public void SetCloseIsShutdown(bool flag) => UpdateSettings("CloseJustClose", flag);

        /// <summary>
        /// 获取关闭按钮是否直接关闭程序
        /// </summary>
        public bool GetCloseIsShutdown => ReadSettingBoolean("CloseJustClose", true);


        /// <summary>
        /// 设置程序是否开机自动运行
        /// </summary>
        public void SetAutoStart(bool flag) => UpdateSettings("AutoStart", flag);

        /// <summary>
        /// 获取程序是否开机自动运行
        /// </summary>
        public bool GetAutoStart => ReadSettingBoolean("AutoStart", false);

        /// <summary>
        /// 设置程序是否开机自动设置壁纸
        /// </summary>
        public void SetAutoSet(bool flag) => UpdateSettings("AutoSet", flag);
        /// <summary>
        /// 设置程序是否开机自动设置壁纸
        /// </summary>
        public bool GetAutoSet => ReadSettingBoolean("AutoSet", false);

        /// <summary>
        /// 获取程序是否第一次运行
        /// </summary>
        public bool GetAppFirstStart()
        {
            var re = ReadSettingBoolean("AppFirstStart", true);
            if (re)
            {
                UpdateSettings("AppFirstStart", false);
                return true;
            }
            return false;
        }

        /// <summary>
        /// 获取图片信息
        /// </summary>
        public string GetCopyright => ReadSetting("TodayImageCopyright");

        /// <summary>
        /// 设置图片信息
        /// </summary>
        /// <param name="copyright"></param>
        public void SetCopyright(string copyright) => UpdateSettings("TodayImageCopyright", copyright);


        /// <summary>
        /// 获取自动设置壁纸时间
        /// </summary>
        public (int hour, int minute) GetAutoSetTime()
        {
            if (DateTime.TryParseExact(ReadSetting("AutoSetTime"), "HHmm", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out DateTime time))
            {
                return (time.Hour, time.Minute);
            }

            return (0, 5);
        }

        public void SetAutoSetTime(int hour, int minute) => UpdateSettings("AutoSetTime", $"{hour:D2}{minute:D2}");

        public DateTime? GetLastAutomaticWallpaperDate()
        {
            var value = ReadSetting("LastAutomaticWallpaperDate");
            return DateTime.TryParseExact(value, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime date)
                ? (DateTime?)date
                : null;
        }

        public void SetLastAutomaticWallpaperDate(DateTime date)
        {
            UpdateSettings("LastAutomaticWallpaperDate", date.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
        }
        #region 私有方法

        /// <summary>
        /// 获取壁纸模式类型
        /// </summary>
        /// <param name="setting"></param>
        /// <returns></returns>
        private WallpaperModeType GetModeType(int setting)
        {
            switch (setting)
            {
                case WALLPAPER_STYLE_FULL:
                    return WallpaperModeType.Full;
                case WALLPAPER_STYLE_ADAPT:
                    return WallpaperModeType.Adapt;
                case WALLPAPER_STYLE_STRETCH:
                    return WallpaperModeType.Stretch;
                case WALLPAPER_STYLE_TILING:
                    return WallpaperModeType.Tiling;
                case WALLPAPER_STYLE_CENTER:
                    return WallpaperModeType.Center;
                case WALLPAPER_STYLE_SPAN:
                    return WallpaperModeType.Span;
                default:
                    return WallpaperModeType.Full;
            }
        }

        /// <summary>
        /// 设置壁纸模式类型
        /// </summary>
        /// <param name="type"></param>
        /// <returns></returns>
        private int SetModeType(WallpaperModeType type)
        {
            switch (type)
            {
                case WallpaperModeType.Full:
                    return WALLPAPER_STYLE_FULL;
                case WallpaperModeType.Adapt:
                    return WALLPAPER_STYLE_ADAPT;
                case WallpaperModeType.Stretch:
                    return WALLPAPER_STYLE_STRETCH;
                case WallpaperModeType.Tiling:
                    return WALLPAPER_STYLE_TILING;
                case WallpaperModeType.Center:
                    return WALLPAPER_STYLE_CENTER;
                case WallpaperModeType.Span:
                    return WALLPAPER_STYLE_SPAN;
                default:
                    return WALLPAPER_STYLE_FULL;
            }
        }

        /// <summary>
        /// 获取壁纸尺寸类型
        /// </summary>
        /// <param name="setting"></param>
        /// <returns></returns>
        private ImageSizeType GetSizeType(int setting)
        {
            switch (setting)
            {
                case SIZE_1200P:
                    return ImageSizeType._1200p;
                case SIZE_1080P:
                    return ImageSizeType._1080p;
                case SIZE_720P:
                    return ImageSizeType._720p;
                default:
                    return ImageSizeType._1080p;
            }
        }

        /// <summary>
        /// 设置壁纸尺寸类型
        /// </summary>
        /// <param name="type"></param>
        /// <returns></returns>
        private int SetSizeType(ImageSizeType type)
        {
            switch (type)
            {
                case ImageSizeType._1200p:
                    return SIZE_1200P;
                case ImageSizeType._1080p:
                    return SIZE_1080P;
                case ImageSizeType._720p:
                    return SIZE_720P;
                default:
                    return SIZE_1080P;
            }
        }

        #endregion

        private Configuration OpenSettings(string path)
        {
            var map = new ExeConfigurationFileMap { ExeConfigFilename = path };
            return ConfigurationManager.OpenMappedExeConfiguration(map, ConfigurationUserLevel.None);
        }

        private string SettingsPath()
        {
            return File.Exists(UserConfigPath)
                ? UserConfigPath
                : Path.Combine(CoreEngine.Current.AppRootDirection, "Config", "Setting.config");
        }

        private string ReadSetting(string key, string fallback = "")
        {
            lock (ConfigurationLock)
            {
                try
                {
                    return OpenSettings(SettingsPath()).AppSettings.Settings[key]?.Value ?? fallback;
                }
                catch (ConfigurationErrorsException ex)
                {
                    CoreEngine.Current.Logger.Warn(ex, "读取设置失败");
                    return fallback;
                }
            }
        }

        private int ReadSettingInt32(string key, int fallback = 0)
        {
            return int.TryParse(ReadSetting(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
                ? value
                : fallback;
        }

        private bool ReadSettingBoolean(string key, bool fallback = true)
        {
            return bool.TryParse(ReadSetting(key), out bool value) ? value : fallback;
        }

        private void UpdateSettings(string key, string value)
        {
            lock (ConfigurationLock)
            {
                try
                {
                    Directory.CreateDirectory(UserDataDirectory);
                    var path = SettingsPath();
                    var config = OpenSettings(path);
                    var settings = config.AppSettings.Settings;
                    if (settings[key] == null)
                        settings.Add(key, value);
                    else
                        settings[key].Value = value;

                    if (path == UserConfigPath)
                        config.Save(ConfigurationSaveMode.Modified);
                    else
                        config.SaveAs(UserConfigPath, ConfigurationSaveMode.Modified);
                }
                catch (Exception ex) when (ex is ConfigurationErrorsException || ex is IOException || ex is UnauthorizedAccessException)
                {
                    CoreEngine.Current.Logger.Error(ex, "保存设置失败");
                }
            }
        }

        private void UpdateSettings(string key, bool value) => UpdateSettings(key, value ? "true" : "false");

        private void UpdateSettings(string key, int value) => UpdateSettings(key, value.ToString(CultureInfo.InvariantCulture));
    }
}
