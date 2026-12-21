using BingWallpaper.Core;
using Vicold.Popup;
using BingWallpaper.Utilities;
using System;
using System.Windows;
using System.Windows.Controls;

namespace BingWallpaper
{
    /// <summary>
    /// SettingWindow.xaml 的交互逻辑
    /// </summary>
    public partial class SettingWindow : Window
    {
        // 当前打开的设置窗口，保证同时只有一个
        private static SettingWindow _openWindow;

        private bool _doNotInvokeCheckMethod = true;
        /// <summary>
        /// 
        /// </summary>
        public SettingWindow()
        {
            InitializeComponent();


            var startup = new RegeditUtil();
            ckbAutoSet.IsChecked = startup.GetAutoSet("autoset");
            ckbAutoStart.IsChecked = startup.GetAutoSet("autostart");
            ckbQuitIsHidden.IsChecked = !CoreEngine.Current.AppSetting.GetCloseIsShutdown;
            var path = CoreEngine.Current.AppSetting.GetImagePath();
            tbImageSavePath.Text = path;
            tbImageSavePath.ToolTip = path;
            var time = CoreEngine.Current.AppSetting.GetAutoSetTime();
            tboxSetHour.Text = time.hour.ToString();
            tboxSetMinute.Text = time.minute.ToString();
            _doNotInvokeCheckMethod = false;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {

        }
        /// <summary>
        /// 打开设置窗口。已经打开时只把它调到前台，不会再开一个。
        /// </summary>
        /// <param name="owner">所属窗口，可为空</param>
        internal static void ShowSingle(Window owner)
        {
            if (_openWindow != null)
            {
                if (_openWindow.WindowState == WindowState.Minimized)
                    _openWindow.WindowState = WindowState.Normal;
                _openWindow.Activate();
                return;
            }

            var window = new SettingWindow();
            if (owner != null && owner.IsVisible)
            {
                window.Owner = owner;
                window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
                window.ShowInTaskbar = false;
            }
            _openWindow = window;
            window.Show();
        }

        private void Window_Closed(object sender, System.EventArgs e)
        {
            if (_openWindow == this)
                _openWindow = null;
        }


        private void ckbQuitIsHidden_Checked(object sender, RoutedEventArgs e)
        {
            if (_doNotInvokeCheckMethod) return;
            var cb = sender as CheckBox;
            if (null == cb) return;
            CoreEngine.Current.AppSetting.SetCloseIsShutdown(!(bool)cb.IsChecked);
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void HeadBar_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            DragMove();
        }

        private void ckbAutoRun_Click(object sender, RoutedEventArgs e)
        {
            var checkBox = (CheckBox)sender;
            var key = (string)checkBox.Tag;
            var startup = new RegeditUtil();
            if (!startup.SetAutoSet(key, checkBox.IsChecked == true))
            {
                checkBox.IsChecked = startup.GetAutoSet(key);
                Alert.Show("无法修改开机启动设置", AlertTheme.Error);
            }
        }
        private void btnCreateLik_Click(object sender, RoutedEventArgs e)
        {
            var re = LikUtil.FastCreate();
            if (re)
            {
                Alert.Show("设置桌面快捷方式成功", AlertTheme.Success);
            }
            else
            {
                var btn = new UserButton("更新", () => { 
                    var re2 = LikUtil.FastCreate(true);
                    if (re2)
                    {
                        Alert.Show("更新桌面快捷方式成功", AlertTheme.Success);
                    }
                    else
                    {
                        Alert.Show("更新桌面快捷方式失败", AlertTheme.Error);
                    }
                });
                btn.LoadAlertTheme(AlertTheme.Warning);
                Alert.Show("", "桌面快捷方式已存在,是否强制更新快捷方式", AlertTheme.Warning, btn, new AlertConfig() { OnlyOneWindowAllowed = true });
            }
        }

        /// <summary>
        /// 选择路径按钮点击事件
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void btnChoosePath_Click(object sender, RoutedEventArgs e)
        {
            var browserDialog = new System.Windows.Forms.FolderBrowserDialog();
            if (browserDialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                string chooseDir = browserDialog.SelectedPath.Trim();
                tbImageSavePath.Text = chooseDir;
                tbImageSavePath.ToolTip = chooseDir;
                CoreEngine.Current.AppSetting.SetImagePath(chooseDir);
            }
        }

        private void btnSetTimeSave_Click(object sender, RoutedEventArgs e)
        {
            if (!int.TryParse(tboxSetHour.Text, out int hour) || hour < 0 || hour > 23
                || !int.TryParse(tboxSetMinute.Text, out int minute) || minute < 0 || minute > 59)
            {
                Alert.Show("请输入有效的时间", AlertTheme.Warning);
                return;
            }
            CoreEngine.Current.AppSetting.SetAutoSetTime(hour, minute);
            SuperEngine.Current.FWatcher.ResetTask();
            Alert.Show("", "已保存", AlertTheme.Default, new AlertConfig() { OnlyOneWindowAllowed = true });
        }
    }
}
