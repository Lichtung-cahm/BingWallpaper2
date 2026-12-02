using BingWallpaper.Core;
using BingWallpaper.Core.Model;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;

namespace BingWallpaper.Utilities
{
    /// <summary>
    /// 注册表工具
    /// </summary>
    class RegeditUtil
    {
        private  Dictionary<string, string[]> _aModel= new Dictionary<string, string[]>()
        {
            {"autostart", new string[]{ "BingWallpaperStart", "必应每日壁纸.exe" } },
            {"autoset", new string[]{ "BingWallpaperAuto", "AutoRunning.exe" } }
        };
        /// <summary>
        /// 设置注册表壁纸样式
        /// </summary>
        public void SetWallpaperStyle(WallpaperModeType type)
        {
            RegistryKey myRegKey = null;
            try
            {
                //设置墙纸显示方式
                myRegKey = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", true);

                //赋值
                //注意：在把数值型的数据赋到注册表里面的时候，
                //如果不加引号，则该键值会成为“REG_DWORD”型；
                //如果加上引号，则该键值会成为“REG_SZ”型。
                string tileWallpaper = "";
                string wallpaperStyle = "";
                switch (type)
                {
                    case WallpaperModeType.Full:
                        tileWallpaper = "0";
                        wallpaperStyle = "10";
                        break;
                    case WallpaperModeType.Adapt:
                        tileWallpaper = "0";
                        wallpaperStyle = "6";
                        break;
                    case WallpaperModeType.Stretch:
                        tileWallpaper = "0";
                        wallpaperStyle = "2";
                        break;
                    case WallpaperModeType.Tiling:
                        tileWallpaper = "1";
                        wallpaperStyle = "2";
                        break;
                    case WallpaperModeType.Center:
                        tileWallpaper = "0";
                        wallpaperStyle = "0";
                        break;
                    case WallpaperModeType.Span:
                        tileWallpaper = "0";
                        wallpaperStyle = "22";
                        break;
                    default:
                        tileWallpaper = "0";
                        wallpaperStyle = "10";
                        break;
                }
                myRegKey.SetValue("TileWallpaper", tileWallpaper.ToString());
                myRegKey.SetValue("WallpaperStyle", wallpaperStyle.ToString());

                //关闭该项,并将改动保存到磁盘
                myRegKey.Close();
            }
            catch
            {
                myRegKey?.Close();
            }
        }

        private const string RunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";

        public bool SetAutoSet(string key, bool enabled)
        {
            var entry = _aModel[key];
            try
            {
                var path = Path.Combine(CoreEngine.Current.AppRootDirection, entry[1]);
                if (enabled && !File.Exists(path))
                    return false;

                using (var run = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (enabled)
                        run.SetValue(entry[0], "\"" + path + "\"", RegistryValueKind.String);
                    else
                        run.DeleteValue(entry[0], throwOnMissingValue: false);
                }
                return true;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException || ex is System.Security.SecurityException || ex is IOException)
            {
                CoreEngine.Current.Logger.Error(ex, "更改开机启动设置失败");
                return false;
            }
        }

        public bool GetAutoSet(string key)
        {
            var entry = _aModel[key];
            try
            {
                using (var run = Registry.CurrentUser.OpenSubKey(RunKey))
                {
                    var command = run?.GetValue(entry[0]) as string;
                    var expected = Path.Combine(CoreEngine.Current.AppRootDirection, entry[1]);
                    return string.Equals(command?.Trim('"'), expected, StringComparison.OrdinalIgnoreCase);
                }
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException || ex is System.Security.SecurityException || ex is IOException)
            {
                CoreEngine.Current.Logger.Warn(ex, "读取开机启动设置失败");
                return false;
            }
        }
    }
}
