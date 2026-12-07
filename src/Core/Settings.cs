using System;
using Microsoft.Win32;

namespace KeyboardLayoutChanger
{
    internal sealed class AppSettings
    {
        public bool AutoSwitchEnabled { get; set; } = true;
        public bool ShowNotifications { get; set; } = true;
    }

    internal static class SettingsStore
    {
        private const string KeyPath = @"Software\KeyboardLayoutChanger";
        private const string AutoSwitchValue = "AutoSwitchEnabled";
        private const string NotificationsValue = "ShowNotifications";

        public static AppSettings Load()
        {
            var settings = new AppSettings();
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(KeyPath))
                {
                    if (key == null)
                        return settings;

                    object auto = key.GetValue(AutoSwitchValue);
                    if (auto is int)
                        settings.AutoSwitchEnabled = (int)auto != 0;

                    object notify = key.GetValue(NotificationsValue);
                    if (notify is int)
                        settings.ShowNotifications = (int)notify != 0;
                }
            }
            catch (Exception ex)
            {
                Log.Error("读取设置失败，使用默认值", ex);
            }
            return settings;
        }

        public static void Save(AppSettings settings)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(KeyPath))
                {
                    if (key == null)
                        return;

                    key.SetValue(AutoSwitchValue, settings.AutoSwitchEnabled ? 1 : 0, RegistryValueKind.DWord);
                    key.SetValue(NotificationsValue, settings.ShowNotifications ? 1 : 0, RegistryValueKind.DWord);
                }
            }
            catch (Exception ex)
            {
                Log.Error("保存设置失败", ex);
            }
        }
    }

    internal static class StartupManager
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "KeyboardLayoutChanger";

        public static bool IsEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath))
                {
                    string value = key?.GetValue(ValueName) as string;
                    if (string.IsNullOrWhiteSpace(value))
                        return false;

                    string expected = BuildCommand();
                    return string.Equals(value.Trim(), expected, StringComparison.OrdinalIgnoreCase);
                }
            }
            catch (Exception ex)
            {
                Log.Error("读取开机启动设置失败", ex);
                return false;
            }
        }

        public static bool SetEnabled(bool enabled)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath))
                {
                    if (key == null)
                        return false;

                    if (enabled)
                        key.SetValue(ValueName, BuildCommand(), RegistryValueKind.String);
                    else
                        key.DeleteValue(ValueName, false);
                }
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("修改开机启动设置失败", ex);
                return false;
            }
        }

        private static string BuildCommand()
        {
            return "\"" + System.Windows.Forms.Application.ExecutablePath + "\" --autostart";
        }
    }
}
