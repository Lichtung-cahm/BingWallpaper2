using BingWallpaper.Core;
using System;
using System.IO;

namespace BingWallpaper.Utilities
{
    /// <summary>
    /// 创建桌面快捷方式
    /// </summary>
    public class LikUtil
    {
        /// <summary>
        /// 快速创建
        /// </summary>
        /// <returns></returns>
        public static bool FastCreate(bool forceCreate = false)
        {
            CoreEngine.Current.Logger.Info($"创建桌面快捷方式");

            var lu = new LikUtil();
            var b1 = lu.CreateDeskTopLik(SuperEngine.Current.AppName, "获取必应每日壁纸作为电脑桌面壁纸，并支持开机自动设置。", Path.Combine(CoreEngine.Current.AppRootDirection, $"{SuperEngine.Current.AppName}.exe"), "logo", forceCreate);
            var b2 = lu.CreateDeskTopLik("一键设置壁纸", "一键设置必应每日壁纸", Path.Combine(CoreEngine.Current.AppRootDirection, "AutoRunning.exe"), "autologo", forceCreate, "--manual");
            return b1 || b2;
        }
        /// <summary>
        /// 创建桌面快捷方式
        /// </summary>
        /// <param name="name">目标名称</param>
        /// <param name="description">目标描述</param>
        /// <param name="targetFilePath">源文件路径</param>
        /// <param name="logoName">logo名称</param>
        /// <returns></returns>
        public bool CreateDeskTopLik(string name, string description, string targetFilePath, string logoName, bool forceCreate,
            string arguments = "")
        {
            var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            var shortcutPath = Path.Combine(desktop, name + ".lnk");
            if (!File.Exists(targetFilePath) || (!forceCreate && File.Exists(shortcutPath)))
                return false;

            try
            {
                var appPath = CoreEngine.Current.AppRootDirection;
                var shellType = Type.GetTypeFromProgID("WScript.Shell", throwOnError: true);
                dynamic shell = Activator.CreateInstance(shellType);
                dynamic shortcut = shell.CreateShortcut(shortcutPath);
                shortcut.TargetPath = targetFilePath;
                shortcut.WorkingDirectory = appPath;
                shortcut.WindowStyle = 1;
                shortcut.Description = description;
                shortcut.IconLocation = Path.Combine(appPath, "Assets", logoName + ".ico");
                shortcut.Arguments = arguments;
                shortcut.Hotkey = "ALT+X";
                shortcut.Save();
                return true;
            }
            catch (Exception ex)
            {
                CoreEngine.Current.Logger.Warn(ex, "创建桌面快捷方式失败");
                return false;
            }
        }
    }
}
