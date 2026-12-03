using BingWallpaper.Core;
using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows;
using System.Windows.Forms;

namespace BingWallpaper.Utilities
{
    public sealed class TaskBarUtil : IDisposable
    {
        private readonly MainWindow mainWindow;
        private readonly NotifyIcon notifyIcon = new NotifyIcon();
        private readonly ContextMenuStrip menu = new ContextMenuStrip();
        private readonly Icon icon;
        private readonly ToolStripMenuItem pauseItem = new ToolStripMenuItem();
        private readonly ToolStripMenuItem pinItem = new ToolStripMenuItem();
        private readonly ToolStripMenuItem undoItem = new ToolStripMenuItem("撤销上一次换图");
        private readonly ToolStripMenuItem statusItem = new ToolStripMenuItem { Enabled = false };

        public TaskBarUtil(MainWindow mainWindow)
        {
            this.mainWindow = mainWindow;
            icon = Icon.ExtractAssociatedIcon(System.Windows.Forms.Application.ExecutablePath);
            notifyIcon.Icon = icon;
            notifyIcon.Text = $"{SuperEngine.Current.AppName} v{SuperEngine.Current.Version}";
            notifyIcon.MouseClick += NotifyIcon_MouseClick;

            menu.Items.Add("打开主界面").Click += (sender, e) => ShowMainWindow();
            menu.Items.Add("设置今日壁纸").Click += async (sender, e) => await mainWindow.SetWallpaperFromUiAsync();
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(pauseItem);
            menu.Items.Add(pinItem);
            menu.Items.Add(undoItem);
            menu.Items.Add(statusItem);
            pauseItem.Click += (sender, e) => mainWindow.TogglePauseForUi();
            pinItem.Click += (sender, e) => mainWindow.TogglePinForUi();
            undoItem.Click += async (sender, e) => await mainWindow.UndoWallpaperFromUiAsync();
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("打开图片保存文件夹").Click += (sender, e) => mainWindow.OpenImageFolder();
            menu.Items.Add("设置").Click += (sender, e) => new SettingWindow().Show();
            menu.Items.Add("退出").Click += (sender, e) => System.Windows.Application.Current.Shutdown();
            menu.Opening += RefreshMenu;

            notifyIcon.ContextMenuStrip = menu;
            notifyIcon.Visible = true;
        }

        private void RefreshMenu(object sender, CancelEventArgs e)
        {
            try
            {
                var status = CoreEngine.Current.WallpaperControls.GetStatus();
                pauseItem.Text = status.paused ? "恢复自动换图" : "暂停自动换图";
                pinItem.Text = status.pinned ? "解除固定壁纸" : "固定当前壁纸";
                pauseItem.Enabled = pinItem.Enabled = true;
                pauseItem.Checked = status.paused;
                pinItem.Checked = status.pinned;
                undoItem.Enabled = status.canUndo;
                statusItem.Text = status.lastChange.HasValue
                    ? $"上次换图 {status.lastChange.Value.ToLocalTime():MM-dd HH:mm}"
                    : "上次换图　暂无记录";
            }
            catch (Exception ex)
            {
                CoreEngine.Current.Logger.Warn(ex, "读取托盘壁纸状态失败");
                pauseItem.Text = "暂停自动换图";
                pinItem.Text = "固定当前壁纸";
                pauseItem.Enabled = pinItem.Enabled = undoItem.Enabled = false;
                statusItem.Text = "壁纸状态暂不可用";
            }
        }

        private void NotifyIcon_MouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
                ShowMainWindow();
        }

        private void ShowMainWindow()
        {
            if (mainWindow.WindowState == WindowState.Minimized)
                mainWindow.WindowState = WindowState.Normal;
            mainWindow.Visibility = Visibility.Visible;
            mainWindow.Activate();
        }

        public void Dispose()
        {
            notifyIcon.Dispose();
            menu.Dispose();
            icon?.Dispose();
        }
    }
}
