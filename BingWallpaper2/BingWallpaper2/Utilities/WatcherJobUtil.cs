using BingWallpaper.Core;
using System;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace BingWallpaper.Utilities
{
    public sealed class WatcherJobUtil
    {
        private DispatcherTimer timer;
        private bool refreshing;
        private DateTime? lastAppliedDate;
        private TimeSpan refreshTime;
        private Func<Task> reloadPreview;

        public void Start(Func<Task> reloadPreview)
        {
            this.reloadPreview = reloadPreview;
            lastAppliedDate = CoreEngine.Current.AppSetting.GetLastAutomaticWallpaperDate();
            ResetTask();
            timer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
            timer.Tick += CheckWallpaper;
            timer.Start();
        }

        public void Stop()
        {
            if (timer == null)
                return;

            timer.Stop();
            timer.Tick -= CheckWallpaper;
            timer = null;
        }

        public void ResetTask()
        {
            var time = CoreEngine.Current.AppSetting.GetAutoSetTime();
            refreshTime = new TimeSpan(time.hour, time.minute, 0);
        }

        private async void CheckWallpaper(object sender, EventArgs e)
        {
            var now = DateTime.Now;
            if (refreshing || now.TimeOfDay < refreshTime || lastAppliedDate == now.Date)
                return;

            refreshing = true;
            try
            {
                if (await CoreEngine.Current.SetAutomaticWallpaperAsync(requiredDate: now.Date) == true)
                {
                    lastAppliedDate = now.Date;
                    CoreEngine.Current.AppSetting.SetLastAutomaticWallpaperDate(now.Date);
                    if (timer != null)
                        await reloadPreview();
                }
            }
            catch (Exception ex)
            {
                CoreEngine.Current.Logger.Error(ex, "自动更新壁纸失败");
            }
            finally
            {
                refreshing = false;
            }
        }
    }
}
