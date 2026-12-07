using System;
using System.IO;
using System.Text;

namespace KeyboardLayoutChanger
{
    internal static class Diagnostics
    {
        public static void Run(string[] args)
        {
            var report = new StringBuilder();
            report.AppendLine("键盘布局自动切换 - 诊断报告");
            report.AppendLine("时间: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            report.AppendLine("系统: " + Environment.OSVersion.VersionString);
            report.AppendLine("进程: " + (Environment.Is64BitProcess ? "64 位" : "32 位"));
            report.AppendLine();

            AppSettings settings = SettingsStore.Load();
            report.AppendLine("设置");
            report.AppendLine("  自动切换: " + (settings.AutoSwitchEnabled ? "启用" : "暂停"));
            report.AppendLine("  显示通知: " + (settings.ShowNotifications ? "是" : "否"));
            report.AppendLine("  开机启动: " + (StartupManager.IsEnabled() ? "是" : "否"));
            report.AppendLine("  日志文件: " + Log.LogPath);
            report.AppendLine();

            var layouts = new LayoutManager();
            IntPtr defaultHkl;
            string defaultHklText = NativeMethods.GetDefaultInputLanguage(out defaultHkl)
                ? "0x" + defaultHkl.ToInt64().ToString("X8")
                : "读取失败";

            report.AppendLine("键盘布局");
            report.AppendLine("  系统默认: " + layouts.GetDefaultLayoutName() + " (" + defaultHklText + ")");
            report.AppendLine("  日式布局: " + (layouts.JapaneseAvailable ? "可用" : "不可用 - " + layouts.JapaneseError));
            report.AppendLine("  美式布局: " + (layouts.UsAvailable ? "可用" : "不可用 - " + layouts.UsError));
            report.AppendLine();

            var detector = new KeyboardDetector();
            KeyboardSnapshot snapshot = detector.Detect();
            report.AppendLine("键盘设备（" + snapshot.Devices.Count + " 个）");
            if (snapshot.Devices.Count == 0)
            {
                report.AppendLine("  未检测到键盘设备");
            }
            else
            {
                foreach (KeyboardDeviceInfo device in snapshot.Devices)
                {
                    report.AppendLine("  [" + device.KindLabel + "] " + device.Name);
                    report.AppendLine("      设备: " + device.InstanceId);
                    report.AppendLine("      父级: " + (device.ParentId ?? "（无）"));
                }
            }

            report.AppendLine();
            report.AppendLine("检测结果");
            report.AppendLine("  场景: " + snapshot.SceneText);
            report.AppendLine("  目标布局: " + LayoutNames.ShortDisplay(snapshot.DesiredTarget));

            string text = report.ToString();
            string reportPath;
            try
            {
                reportPath = ResolveReportPath(args);
            }
            catch
            {
                reportPath = Path.Combine(Path.GetTempPath(), "KeyboardLayoutChanger-diagnostics.txt");
            }

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
                File.WriteAllText(reportPath, text, new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                TryWriteToConsole("无法写入诊断报告：" + ex.Message);
            }

            TryWriteToConsole(text);
            TryWriteToConsole("诊断报告已保存到：" + reportPath);
        }

        private static string ResolveReportPath(string[] args)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "--diagnose", StringComparison.OrdinalIgnoreCase) &&
                    i + 1 < args.Length &&
                    !args[i + 1].StartsWith("-", StringComparison.Ordinal))
                {
                    return Path.GetFullPath(args[i + 1]);
                }
            }

            return Path.Combine(Path.GetTempPath(), "KeyboardLayoutChanger-diagnostics.txt");
        }

        private static void TryWriteToConsole(string text)
        {
            try
            {
                if (NativeMethods.AttachConsole(0xFFFFFFFF) ||
                    NativeMethods.AllocConsole())
                {
                    var writer = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false))
                    {
                        AutoFlush = true
                    };
                    Console.SetOut(writer);
                    Console.WriteLine(text);
                }
            }
            catch
            {
                // Diagnostics are still written to the report file.
            }
        }
    }
}
