using BingWallpaper.Utilities;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Vicold.Popup;

namespace BingWallpaper
{
    /// <summary>
    /// App.xaml 的交互逻辑
    /// </summary>
    public partial class App : Application
    {
        private const string InstanceMutexName = @"Local\BingWallpaper2.Main";
        private static Mutex instanceMutex;
        private bool showingError;

        /// <summary>
        /// 程序启动
        /// </summary>
        /// <param name="e"></param>
        protected override void OnStartup(StartupEventArgs e)
        {
            RegisterErrorHandlers();
            Core.CoreEngine.Current.Logger.Info("程序启动");
            base.OnStartup(e);
#if !DEBUG
            RunOrExit();
            var isFirstRun = Core.CoreEngine.Current.AppSetting.GetAppFirstStart();
            if (isFirstRun)
            {
                Core.CoreEngine.Current.Logger.Info($"程序安装或升级后第一次启动");
                var re = LikUtil.FastCreate(true);
            }
#endif
        }

        protected override void OnExit(ExitEventArgs e)
        {
            if (instanceMutex != null)
            {
                try
                {
                    instanceMutex.ReleaseMutex();
                }
                catch (ApplicationException)
                {
                }
                instanceMutex.Dispose();
                instanceMutex = null;
            }
            base.OnExit(e);
        }

        #region 全局异常处理

        /// <summary>
        /// 记录所有未处理的异常。界面上的异常不再让程序直接闪退。
        /// </summary>
        private void RegisterErrorHandlers()
        {
            DispatcherUnhandledException += App_DispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += (sender, args) =>
                Core.CoreEngine.Current.Logger.Error(args.ExceptionObject as Exception,
                    $"未处理的异常，程序即将退出：{args.ExceptionObject}");
            TaskScheduler.UnobservedTaskException += (sender, args) =>
            {
                Core.CoreEngine.Current.Logger.Error(args.Exception, "后台任务出现未处理的异常");
                args.SetObserved();
            };
        }

        private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            Core.CoreEngine.Current.Logger.Error(e.Exception, "界面出现未处理的异常");

            // 主窗口还没建好时出错，继续运行只会留下一个看不见的进程，所以照常退出。
            if (MainWindow == null || !MainWindow.IsLoaded)
                return;

            e.Handled = true;
            if (showingError)
                return;

            showingError = true;
            try
            {
                Alert.Show("程序遇到一个错误，已记录到日志", AlertTheme.Error);
            }
            catch (Exception ex)
            {
                Core.CoreEngine.Current.Logger.Error(ex, "显示错误提示失败");
            }
            finally
            {
                showingError = false;
            }
        }

        #endregion

        #region 检测程序是否重复执行
        /// <summary>
        /// The main entry point for the application.
        /// </summary>
        [STAThread]

        /// 该函数设置由不同线程产生的窗口的显示状态  
        /// </summary>  
        /// <param name="hWnd">窗口句柄</param>  
        /// <param name="cmdShow">指定窗口如何显示。查看允许值列表，请查阅ShowWlndow函数的说明部分</param>  
        /// <returns>如果函数原来可见，返回值为非零；如果函数原来被隐藏，返回值为零</returns>  
        [DllImport("User32.dll")]
        private static extern bool ShowWindowAsync(IntPtr hWnd, int cmdShow);

        /// <summary>  
        ///  该函数将创建指定窗口的线程设置到前台，并且激活该窗口。键盘输入转向该窗口，并为用户改各种可视的记号。  
        ///  系统给创建前台窗口的线程分配的权限稍高于其他线程。   
        /// </summary>  
        /// <param name="hWnd">将被激活并被调入前台的窗口句柄</param>  
        /// <returns>如果窗口设入了前台，返回值为非零；如果窗口未被设入前台，返回值为零</returns>  
        [DllImport("User32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);
        private const int SW_SHOWNOMAL = 1;


        static void RunOrExit()
        {
            bool createdNew = true;
            try
            {
                // 用命名互斥量判断是否已有实例，不会把同名的其他程序误判为本程序。
                instanceMutex = new Mutex(true, InstanceMutexName, out createdNew);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException || ex is WaitHandleCannotBeOpenedException)
            {
                Core.CoreEngine.Current.Logger.Warn(ex, "检测重复启动失败，按首次启动处理");
            }

            if (createdNew)
                return;

            instanceMutex.Dispose();
            instanceMutex = null;
            Core.CoreEngine.Current.Logger.Info($"重复打开，应用程序已经在运行中");
            var process = RunningInstance();
            if (process != null)
                HandleRunningInstance(process);
            MessageBox.Show("程序已在运行中，请勿重复开启", "提醒");
            System.Environment.Exit(0);
        }
        private static void HandleRunningInstance(Process instance)
        {
            ShowWindowAsync(instance.MainWindowHandle, SW_SHOWNOMAL);   //显示  
            SetForegroundWindow(instance.MainWindowHandle); //当到最前端  

        }

        /// <summary>
        /// 找到从同一个 exe 启动的另一个进程，用来把它的窗口调到前台。
        /// </summary>
        private static Process RunningInstance()
        {
            Process currentProcess = Process.GetCurrentProcess();
            string currentPath = currentProcess.MainModule.FileName;
            foreach (Process process in Process.GetProcessesByName(currentProcess.ProcessName))
            {
                if (process.Id == currentProcess.Id)
                    continue;

                try
                {
                    if (string.Equals(process.MainModule.FileName, currentPath, StringComparison.OrdinalIgnoreCase))
                        return process;
                }
                catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException)
                {
                    // 没有权限读取或进程已退出，跳过。
                }
            }
            return null;
        }

        #endregion
    }
}
