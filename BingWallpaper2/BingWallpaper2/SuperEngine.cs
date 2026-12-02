using BingWallpaper.Utilities;
using System.Reflection;

namespace BingWallpaper
{
    public sealed class SuperEngine
    {
        public static SuperEngine Current { get; } = new SuperEngine();

        private SuperEngine()
        {
        }

        public string Version => Assembly.GetExecutingAssembly().GetName().Version.ToString();
        public string AppName => Assembly.GetExecutingAssembly().GetName().Name;
        public WatcherJobUtil FWatcher { get; } = new WatcherJobUtil();
    }
}
