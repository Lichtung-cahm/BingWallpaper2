
using BingWallpaper.Core;
using BingWallpaper.Core.Model;
using Vicold.Popup;
using BingWallpaper.Utilities;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace BingWallpaper
{
    /// <summary>
    /// MainWindow.xaml 的交互逻辑
    /// </summary>
    public partial class MainWindow : Window
    {
        private bool _doNotInvokeCheckMethod = true;
        private bool _isPackUp = true;
        private bool _isWindowNormal = true;
        private TaskBarUtil taskBarUtil;
        private int previewRequest;
        private AlbumWindow albumWindow;
        /// <summary>
        /// 主窗体
        /// </summary>
        public MainWindow()
        {
            InitializeComponent();
            CoreEngine.Current.Logger.Info("============主界面启动，UI初始化开始============");
            InitializeUI();
            CoreEngine.Current.Logger.Info("============主界面启动，UI初始化结束============");

            Loaded += async (sender, args) => await SetAppBackgroundAsync();
            SuperEngine.Current.FWatcher.Start(() => SetAppBackgroundAsync());
        }

        #region 初始化

        /// <summary>
        /// 初始化界面
        /// </summary>
        private void InitializeUI()
        {
            cbImageSize.ItemsSource = CoreEngine.Current.ImageSizeList;
            cbImageSize.DisplayMemberPath = "Name";
            cbImageSize.SelectedIndex = CoreEngine.Current.ImageSizeList.ToList().FindIndex(s => s.Type == CoreEngine.Current.AppSetting.GetSizeMode);

            cbWallpaperStyle.ItemsSource = CoreEngine.Current.WallpaperStyleList;
            cbWallpaperStyle.DisplayMemberPath = "Name";
            cbWallpaperStyle.SelectedIndex = CoreEngine.Current.WallpaperStyleList.ToList().FindIndex(s => s.Type == CoreEngine.Current.AppSetting.GetStyleMode);

            _doNotInvokeCheckMethod = false;
            PackUp(_isPackUp);

            //设置托盘图标
            taskBarUtil = new TaskBarUtil(this);
        }

        /// <summary>
        /// 设置应用背景
        /// </summary>
        /// <param name="force">强制从网络获取</param>
        /// <param name="showSuccess">显示获取成功弹框</param>
        private async Task SetAppBackgroundAsync(bool force = false, bool showSuccess = false)
        {
            int request = ++previewRequest;
            var preview = await CoreEngine.Current.GetWallpaperImageAsync(force);
            using (preview.image)
            {
                if (request != previewRequest)
                    return;

                if (preview.image == null)
                {
                    Alert.Show("获取图片资源失败", AlertTheme.Error);
                    return;
                }

                tbImageCopyright.ToolTip = tbImageCopyright.Text = preview.copyright ?? "";
                ImgPreview.Source = new WPFSupportFormat().ChangeBitmapToImageSource(preview.image);
                if (showSuccess)
                    Alert.Show("获取图片资源成功", AlertTheme.Success);
            }
        }

        internal async Task SetWallpaperFromUiAsync()
        {
            if (!btnSetWallpaper.IsEnabled)
                return;

            btnSetWallpaper.IsEnabled = false;
            try
            {
                bool success = await CoreEngine.Current.SetWallpaperAsync();
                Alert.Show(success ? "设置成功" : "设置失败", success ? AlertTheme.Success : AlertTheme.Error);
            }
            finally
            {
                btnSetWallpaper.IsEnabled = true;
            }
        }
        #endregion

        #region 窗体事件

        /// <summary>
        /// 窗体关闭事件
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void Window_Closed(object sender, System.EventArgs e)
        {
            previewRequest++;
            SuperEngine.Current.FWatcher.Stop();
            taskBarUtil?.Dispose();
        }


        /// <summary>
        /// 窗体状态变化事件
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void Window_StateChanged(object sender, System.EventArgs e)
        {
            var w = sender as Window;
            var state = w.WindowState;
            if (state == WindowState.Normal)
            {
                BtnMaxi.Content = ((char)0xEF2E).ToString();
                BtnMaxi.ToolTip = "最大化";
                _isWindowNormal = true;
            }
            else if (state == WindowState.Maximized)
            {
                BtnMaxi.Content = ((char)0xEF2F).ToString();
                BtnMaxi.ToolTip = "向下还原";
                _isWindowNormal = false;
            }
        }
        #endregion

        #region 成员事件

        #region 下方控件

        /// <summary>
        /// 设置壁纸按钮点击事件
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private async void btnSetWallpaper_Click(object sender, RoutedEventArgs e)
        {
            await SetWallpaperFromUiAsync();
        }

        /// <summary>
        /// 图片尺寸选择事件
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private async void cbImageSize_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (_doNotInvokeCheckMethod) return;
            var item = (ImageSizeModel)cbImageSize.SelectedItem;
            CoreEngine.Current.AppSetting.SetSizeMode(item.Type);
            bool success = await CoreEngine.Current.SetWallpaperAsync();
            if (!success)
                Alert.Show("设置失败", AlertTheme.Error);
            await SetAppBackgroundAsync();
        }

        /// <summary>
        /// 壁纸模式选择事件
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void cbWallpaperStyle_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (_doNotInvokeCheckMethod) return;
            var item = (WallpaperStyleModel)cbWallpaperStyle.SelectedItem;
            CoreEngine.Current.AppSetting.SetStyleMode(item.Type);
            new RegeditUtil().SetWallpaperStyle(item.Type);
        }

        /// <summary>
        /// 刷新按钮点击事件
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private async void btnReflush_Click(object sender, RoutedEventArgs e)
        {
            await SetAppBackgroundAsync(force: true, showSuccess: true);
        }
        #endregion

        #region 左上方工具栏

        /// <summary>
        /// 设置按钮点击事件
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void BtnOpenSetting_Click(object sender, RoutedEventArgs e)
        {
            //创建启动对象
            // System.Diagnostics.ProcessStartInfo startInfo = new System.Diagnostics.ProcessStartInfo();
            // startInfo.UseShellExecute = true;
            // startInfo.WorkingDirectory = Environment.CurrentDirectory;
            // startInfo.FileName = System.Windows.Forms.Application.ExecutablePath;
            // //设置启动动作,确保以管理员身份运行
            //     startInfo.Verb = "runas";
            //System.Diagnostics.Process.Start(startInfo);
            var sw = new SettingWindow();
            sw.Owner = this;
            sw.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            sw.ShowInTaskbar = false;
            sw.Show();
        }
        /// <summary>
        /// 升级按钮点击事件
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void BtnUpdate_Click(object sender, RoutedEventArgs e)
        {
            Process.Start(new ProcessStartInfo("https://github.com/Lichtung-cahm/BingWallpaper2/releases")
            {
                UseShellExecute = true
            });
        }
        /// <summary>
        /// 打开图片文件夹按钮点击事件
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void BtnOpenImageFolder_Click(object sender, RoutedEventArgs e)
        {
            OpenImageFolder();
        }

        internal void OpenImageFolder()
        {
            try
            {
                var path = CoreEngine.Current.AppSetting.GetImagePath();
                Directory.CreateDirectory(path);
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                CoreEngine.Current.Logger.Error(ex, "打开图片文件夹失败");
                Alert.Show("无法打开图片文件夹", AlertTheme.Error);
            }
        }
        /// <summary>
        /// 关于按钮点击事件
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void BtnAbout_Click(object sender, RoutedEventArgs e)
        {
            var about = new AboutWindow();
            about.Owner = this;
            about.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            about.ShowInTaskbar = false;
            about.Show();
        }

        /// <summary>
        /// 下载按钮点击事件
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void BtnDownload_Click(object sender, RoutedEventArgs e)
        {
            var dw = new DownloadWindow();
            // dw.Owner = this;
            dw.Show();
        }

        private void BtnAlbum_Click(object sender, RoutedEventArgs e)
        {
            if (albumWindow != null)
            {
                if (albumWindow.WindowState == WindowState.Minimized)
                    albumWindow.WindowState = WindowState.Normal;
                albumWindow.Activate();
                return;
            }

            albumWindow = new AlbumWindow { Owner = this };
            albumWindow.Closed += (window, args) => albumWindow = null;
            albumWindow.Show();
        }

/// <summary>
        /// 收起/展开按钮点击事件
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void BtnPackUp_Click(object sender, RoutedEventArgs e)
        {
            PackUp(_isPackUp);
        }

        #endregion

        #region 右上方按钮

        /// <summary>
        /// 反馈按钮点击事件
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void BtnFeedback_Click(object sender, RoutedEventArgs e)
        {
            var proc = new Process();
            proc.StartInfo.FileName = "https://forms.office.com/Pages/ResponsePage.aspx?id=DQSIkWdsW0yxEjajBLZtrQAAAAAAAAAAAAO__cwTRKlUOUFMOVJHRlhTMDhZUDRRU05YMzlHOTFDNy4u";
            proc.Start();
        }

        /// <summary>
        /// 关闭按钮点击事件
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            var justShutdown = CoreEngine.Current.AppSetting.GetCloseIsShutdown;
            if (justShutdown)
            {
                Close();
            }
            else
            {
                this.Visibility = Visibility.Hidden;
            }
        }

        /// <summary>
        /// 最大化按钮点击事件
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void BtnMaxi_Click(object sender, RoutedEventArgs e)
        {
            if (_isWindowNormal)
            {
                WindowState = WindowState.Maximized;
            }
            else
            {
                WindowState = WindowState.Normal;
            }
        }

        /// <summary>
        /// 最小化按钮点击事件
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void BtnMini_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        #endregion

        #region 其他

        /// <summary>
        /// 背景图片拖拽事件
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void ImgPreview_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            DragMove();
        }

        #endregion

        #endregion

        #region 成员方法

        /// <summary>
        /// 工具栏收起/展开
        /// </summary>
        /// <param name="isPackUp"></param>
        private void PackUp(bool isPackUp)
        {
            _isPackUp = !_isPackUp;
            foreach (var ctl in SpToolBar.Children)
            {
                var ctlEle = ctl as Grid;
                if (null != ctlEle.Tag && ctlEle.Tag.ToString() == "UnPack") continue;
                ctlEle.Visibility = isPackUp ? Visibility.Collapsed : Visibility.Visible;
            }
            BtnPackUp.Content = isPackUp ? ((char)0xF0D6).ToString() : ((char)0xF0D5).ToString();
            BtnPackUp.ToolTip = isPackUp ? "展开" : "收起";
        }

        #endregion

    }
}
