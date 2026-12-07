using System;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace KeyboardLayoutChanger
{
    internal static class Program
    {
        internal static readonly int ShowWindowMessage =
            NativeMethods.RegisterWindowMessage("KeyboardLayoutChanger.ShowMainWindow.v1");

        private const string MutexName = @"Local\KeyboardLayoutChanger.SingleInstance.v1";

        [STAThread]
        private static void Main(string[] args)
        {
            if (args.Any(a => string.Equals(a, "--diagnose", StringComparison.OrdinalIgnoreCase)))
            {
                Diagnostics.Run(args);
                return;
            }

            bool createdNew;
            using (var mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    NativeMethods.PostMessage(
                        NativeMethods.HWND_BROADCAST,
                        (uint)ShowWindowMessage,
                        IntPtr.Zero,
                        IntPtr.Zero);
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += OnThreadException;
                AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

                Log.Info("程序启动，版本 " + Application.ProductVersion +
                         "，参数：" + string.Join(" ", args));

                bool startHidden = args.Any(a =>
                    string.Equals(a, "--autostart", StringComparison.OrdinalIgnoreCase));

                try
                {
                    using (var context = new TrayApplicationContext(startHidden))
                    {
                        Application.Run(context);
                    }
                }
                catch (Exception ex)
                {
                    Log.Error("程序发生致命错误", ex);
                    MessageBox.Show(
                        "程序发生错误，已写入日志：\n" + Log.LogPath + "\n\n" + ex.Message,
                        "键盘布局自动切换",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
                finally
                {
                    Log.Info("程序退出");
                }
            }
        }

        private static void OnThreadException(object sender, ThreadExceptionEventArgs e)
        {
            Log.Error("界面线程发生未处理异常", e.Exception);
            MessageBox.Show(
                "程序发生错误，已写入日志：\n" + Log.LogPath + "\n\n" + e.Exception.Message,
                "键盘布局自动切换",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }

        private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            Log.Error("发生未处理异常", e.ExceptionObject as Exception);
        }
    }
}
