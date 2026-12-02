using BingWallpaper.Core;
using Vicold.Popup;
using System;

namespace BingWallpaperAuto
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            var engine = CoreEngine.Current;
            if (engine.SetWallpaperAsync().GetAwaiter().GetResult())
                return;

            engine.Logger.Error("开机自动设置壁纸失败");
            Alert.Show("设置失败", AlertTheme.Error);
        }
    }
}
