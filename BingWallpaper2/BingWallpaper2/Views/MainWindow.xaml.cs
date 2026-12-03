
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
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace BingWallpaper
{
    /// <summary>
    /// MainWindow.xaml 的交互逻辑
    /// </summary>
    public partial class MainWindow : Window
    {
        private bool _doNotInvokeCheckMethod = true;
        private TaskBarUtil taskBarUtil;
        private int previewRequest;
        private AlbumWindow albumWindow;
        private bool undoingWallpaper;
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
            PreviewActivity.Visibility = Visibility.Visible;
            btnReflush.IsEnabled = false;
            try
            {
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

                    ImgPreview.Source = new WPFSupportFormat().ChangeBitmapToImageSource(preview.image);
                    tbImageCopyright.Text = preview.copyright ?? "";
                    PreviewCaption.ToolTip = tbImageCopyright.Text;
                    PreviewCaption.Visibility = string.IsNullOrWhiteSpace(tbImageCopyright.Text)
                        ? Visibility.Collapsed
                        : Visibility.Visible;
                    if (showSuccess)
                        Alert.Show("获取图片资源成功", AlertTheme.Success);
                }
            }
            finally
            {
                if (request == previewRequest)
                {
                    PreviewActivity.Visibility = Visibility.Collapsed;
                    btnReflush.IsEnabled = true;
                }
            }
        }

        internal async Task SetWallpaperFromUiAsync()
        {
            if (!btnSetWallpaper.IsEnabled)
                return;

            btnSetWallpaper.IsEnabled = false;
            WallpaperActionLabel.Text = "正在设置…";
            try
            {
                bool success = await CoreEngine.Current.SetWallpaperAsync();
                Alert.Show(success ? "设置成功" : "设置失败", success ? AlertTheme.Success : AlertTheme.Error);
            }
            finally
            {
                WallpaperActionLabel.Text = "设为壁纸";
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
            if (BtnMaxi == null)
                return;

            bool maximized = WindowState == WindowState.Maximized;
            BtnMaxi.Content = maximized ? "\uE923" : "\uE922";
            string action = maximized ? "还原窗口" : "最大化";
            BtnMaxi.ToolTip = action;
            AutomationProperties.SetName(BtnMaxi, action);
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
            bool? success = await CoreEngine.Current.SetAutomaticWallpaperAsync();
            if (success == false)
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

        private void BtnMore_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var status = CoreEngine.Current.WallpaperControls.GetStatus();
                PinWallpaperMenuItem.Header = status.pinned ? "解除固定壁纸" : "固定当前壁纸";
                PinWallpaperMenuItem.IsEnabled = true;
                UndoWallpaperMenuItem.IsEnabled = status.canUndo && !undoingWallpaper;
            }
            catch (Exception ex)
            {
                CoreEngine.Current.Logger.Warn(ex, "读取壁纸状态失败");
                PinWallpaperMenuItem.IsEnabled = false;
                UndoWallpaperMenuItem.IsEnabled = false;
            }
            var button = (Button)sender;
            button.ContextMenu.PlacementTarget = button;
            button.ContextMenu.IsOpen = true;
        }

        private void BtnPinWallpaper_Click(object sender, RoutedEventArgs e) => TogglePinForUi();

        private async void BtnUndoWallpaper_Click(object sender, RoutedEventArgs e) => await UndoWallpaperFromUiAsync();

        internal void TogglePinForUi()
        {
            ToggleWallpaperOption(CoreEngine.Current.WallpaperControls.TogglePin, "已固定当前壁纸", "已解除固定");
        }

        internal void TogglePauseForUi()
        {
            ToggleWallpaperOption(CoreEngine.Current.WallpaperControls.TogglePause, "已暂停自动换图", "已解除自动换图暂停");
        }

        private static void ToggleWallpaperOption(Func<bool> toggle, string enabled, string disabled)
        {
            try
            {
                Alert.Show(toggle() ? enabled : disabled, AlertTheme.Success);
            }
            catch (Exception ex)
            {
                CoreEngine.Current.Logger.Error(ex, "保存壁纸设置失败");
                Alert.Show("无法保存壁纸设置", AlertTheme.Error);
            }
        }

        internal async Task UndoWallpaperFromUiAsync()
        {
            if (undoingWallpaper)
                return;

            undoingWallpaper = true;
            try
            {
                bool restored = await Task.Run(CoreEngine.Current.WallpaperControls.Undo);
                Alert.Show(restored ? "已恢复上一张壁纸" : "上一张壁纸已不可用",
                    restored ? AlertTheme.Success : AlertTheme.Warning);
            }
            catch (Exception ex)
            {
                CoreEngine.Current.Logger.Error(ex, "恢复上一张壁纸失败");
                Alert.Show("无法恢复上一张壁纸", AlertTheme.Error);
            }
            finally
            {
                undoingWallpaper = false;
            }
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
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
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

        private void PreviewFrame_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            PreviewFrame.Clip = new RectangleGeometry(new Rect(e.NewSize), 22, 22);
        }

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

    }
}
