using BingWallpaper.Core;
using Vicold.Popup;
using System;

namespace BingWallpaperAuto
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            var engine = CoreEngine.Current;
            bool manual = Array.Exists(args, arg => arg == "--manual");
            bool? result = manual
                ? engine.SetWallpaperAsync().GetAwaiter().GetResult()
                : engine.SetAutomaticWallpaperAsync().GetAwaiter().GetResult();
            if (result != false)
                return;

            engine.Logger.Error("开机自动设置壁纸失败");
            Alert.Show("设置失败", AlertTheme.Error);
        }
    }
}
