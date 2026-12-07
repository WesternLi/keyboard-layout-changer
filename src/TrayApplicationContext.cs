using System;
using System.Drawing;
using System.Windows.Forms;

namespace KeyboardLayoutChanger
{
    internal sealed class TrayApplicationContext : ApplicationContext
    {
        private readonly AppSettings _settings;
        private readonly AutoSwitchService _service;
        private readonly NotifyIcon _notifyIcon;
        private readonly ContextMenuStrip _menu;
        private readonly MainForm _mainForm;
        private readonly Icon _formIcon;
        private readonly Icon _trayIdleIcon;
        private readonly Icon _trayJpIcon;
        private readonly Icon _trayUsIcon;
        private readonly ToolStripMenuItem _statusItem;
        private readonly ToolStripMenuItem _japaneseItem;
        private readonly ToolStripMenuItem _usItem;
        private readonly ToolStripMenuItem _autoItem;
        private readonly ToolStripMenuItem _notifyItem;
        private readonly ToolStripMenuItem _startupItem;
        private bool _exiting;
        private bool _hideHintShown;

        public TrayApplicationContext(bool startHidden)
        {
            _settings = SettingsStore.Load();

            _formIcon = AppIcons.LoadLarge("app.ico");
            _trayIdleIcon = AppIcons.LoadTray("app.ico");
            _trayJpIcon = AppIcons.LoadTray("tray-jp.ico");
            _trayUsIcon = AppIcons.LoadTray("tray-us.ico");

            _service = new AutoSwitchService(_settings);

            _menu = new ContextMenuStrip();
            _statusItem = new ToolStripMenuItem("正在检测键盘…")
            {
                Enabled = false,
                Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold, GraphicsUnit.Point)
            };
            _japaneseItem = new ToolStripMenuItem("切换为日式键盘");
            _usItem = new ToolStripMenuItem("切换为美式 QWERTY");
            _autoItem = new ToolStripMenuItem("启用自动切换");
            _notifyItem = new ToolStripMenuItem("切换布局时显示通知");
            _startupItem = new ToolStripMenuItem("开机时自动启动");

            var openItem = new ToolStripMenuItem("打开主窗口") { Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold, GraphicsUnit.Point) };
            var manualHeader = new ToolStripMenuItem("手动切换") { Enabled = false };
            var exitItem = new ToolStripMenuItem("退出");

            _menu.Items.Add(_statusItem);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(openItem);
            _menu.Items.Add(manualHeader);
            _menu.Items.Add(_japaneseItem);
            _menu.Items.Add(_usItem);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(_autoItem);
            _menu.Items.Add(_notifyItem);
            _menu.Items.Add(_startupItem);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(exitItem);
            _menu.Opening += OnMenuOpening;

            openItem.Click += (s, e) => ShowMainWindow();
            _japaneseItem.Click += (s, e) => SwitchManually(LayoutTarget.Japanese);
            _usItem.Click += (s, e) => SwitchManually(LayoutTarget.Us);
            _autoItem.Click += (s, e) => ApplyAutoSwitchSetting(!_settings.AutoSwitchEnabled);
            _notifyItem.Click += (s, e) => ApplyNotificationsSetting(!_settings.ShowNotifications);
            _startupItem.Click += (s, e) => ApplyStartupSetting(!StartupManager.IsEnabled());
            exitItem.Click += (s, e) => ExitApplication();

            _notifyIcon = new NotifyIcon
            {
                Icon = _trayIdleIcon,
                Text = "键盘布局自动切换",
                Visible = true,
                ContextMenuStrip = _menu
            };
            _notifyIcon.MouseClick += OnTrayMouseClick;
            _notifyIcon.BalloonTipClicked += (s, e) => ShowMainWindow();

            _mainForm = new MainForm(_service, _formIcon, StartupManager.IsEnabled());
            _mainForm.AutoSwitchEnabledChanged += ApplyAutoSwitchSetting;
            _mainForm.NotificationsEnabledChanged += ApplyNotificationsSetting;
            _mainForm.StartWithWindowsChanged += ApplyStartupSetting;
            _mainForm.ApplyNowRequested += ApplyNow;
            _mainForm.HideToTrayHintRequested += OnHideToTrayHint;

            _service.StatusChanged += OnStatusChanged;
            _service.AutoSwitched += OnAutoSwitched;
            _service.OperationFailed += OnOperationFailed;

            _service.Start();

            if (!startHidden)
                _mainForm.ShowFromTray();
        }

        private void ApplyAutoSwitchSetting(bool enabled)
        {
            if (_settings.AutoSwitchEnabled == enabled)
                return;

            _service.SetAutoSwitchEnabled(enabled);
            SettingsStore.Save(_settings);
            _autoItem.Checked = enabled;
        }

        private void ApplyNotificationsSetting(bool enabled)
        {
            if (_settings.ShowNotifications == enabled)
                return;

            _settings.ShowNotifications = enabled;
            SettingsStore.Save(_settings);
            _service.SetShowNotifications(enabled);
            _notifyItem.Checked = enabled;        }

        private void ApplyStartupSetting(bool enabled)
        {
            bool success = StartupManager.SetEnabled(enabled);
            bool actual = StartupManager.IsEnabled();

            if (!success)
            {
                MessageBox.Show(_mainForm, "无法修改开机启动设置，请检查当前用户权限。",
                    "键盘布局自动切换", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            _startupItem.Checked = actual;
            _mainForm.SetStartupChecked(actual);
        }

        private void ApplyNow()
        {
            if (!_service.ApplyCurrentScenario(out string error))
                _mainForm.ShowSwitchError(error);
        }

        private void SwitchManually(LayoutTarget target)
        {
            if (!_service.SwitchManually(target, out string error))
                ShowBalloon("键盘布局切换失败", error, ToolTipIcon.Warning);
        }

        private void OnStatusChanged(object sender, StatusChangedEventArgs e)
        {
            AppStatus status = e.Status;
            _mainForm.UpdateStatus(status);

            Icon icon = _trayIdleIcon;
            if (status.DefaultTarget == LayoutTarget.Japanese)
                icon = _trayJpIcon;
            else if (status.DefaultTarget == LayoutTarget.Us)
                icon = _trayUsIcon;

            if (!ReferenceEquals(_notifyIcon.Icon, icon))
                _notifyIcon.Icon = icon;

            string scene = status.Keyboards.HasExternal ? "外接键盘" :
                status.Keyboards.HasInternal ? "内置键盘" : "未检测到键盘";
            string tip = "键盘布局自动切换 · " + status.DefaultLayoutName;
            if (tip.Length > 63)
                tip = tip.Substring(0, 63);
            _notifyIcon.Text = tip;

            _statusItem.Text = "当前：" + status.DefaultLayoutName + " · " + scene;
            if (!status.AutoSwitchEnabled)
                _statusItem.Text += "（已暂停）";

            _japaneseItem.Enabled = status.JapaneseAvailable;
            _usItem.Enabled = true;
            _autoItem.Checked = status.AutoSwitchEnabled;
            _notifyItem.Checked = status.ShowNotifications;
            _startupItem.Checked = StartupManager.IsEnabled();
        }

        private void OnAutoSwitched(object sender, AutoSwitchedEventArgs e)
        {
            if (!_settings.ShowNotifications || _exiting)
                return;

            if (e.Target == LayoutTarget.Us)
            {
                ShowBalloon("已切换到美式 QWERTY",
                    "检测到外接键盘，键盘布局已自动切换。",
                    ToolTipIcon.Info);
            }
            else
            {
                ShowBalloon("已切换到日式键盘布局",
                    "检测到当前仅使用内置键盘，键盘布局已自动切换。",
                    ToolTipIcon.Info);
            }
        }

        private void OnOperationFailed(object sender, AutoSwitchFailedEventArgs e)
        {
            if (_exiting)
                return;

            string message = e.Message;
            if (message != null && message.Length > 220)
                message = message.Substring(0, 220) + "…";

            ShowBalloon("自动切换键盘布局失败", message, ToolTipIcon.Warning);
        }

        private void OnHideToTrayHint()
        {
            if (_hideHintShown)
                return;

            _hideHintShown = true;
            ShowBalloon("程序仍在后台运行",
                "键盘布局自动切换已最小化到托盘，双击托盘图标可重新打开。",
                ToolTipIcon.Info);
        }

        private void OnMenuOpening(object sender, System.ComponentModel.CancelEventArgs e)
        {
            _autoItem.Checked = _settings.AutoSwitchEnabled;
            _notifyItem.Checked = _settings.ShowNotifications;
            _startupItem.Checked = StartupManager.IsEnabled();

            AppStatus status = _service.CurrentStatus;
            if (status != null)
            {
                _statusItem.Text = "当前：" + status.DefaultLayoutName + " · " +
                    (status.Keyboards.HasExternal ? "外接键盘" :
                     status.Keyboards.HasInternal ? "内置键盘" : "未检测到键盘");
                if (!status.AutoSwitchEnabled)
                    _statusItem.Text += "（已暂停）";
                _japaneseItem.Enabled = status.JapaneseAvailable;
            }
        }

        private void OnTrayMouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
                ShowMainWindow();
        }

        private void ShowMainWindow()
        {
            if (_exiting)
                return;
            _mainForm.ShowFromTray();
        }

        private void ShowBalloon(string title, string text, ToolTipIcon icon)
        {
            try
            {
                _notifyIcon.BalloonTipTitle = title;
                _notifyIcon.BalloonTipText = string.IsNullOrWhiteSpace(text) ? " " : text;
                _notifyIcon.BalloonTipIcon = icon;
                _notifyIcon.ShowBalloonTip(5000);
            }
            catch (Exception ex)
            {
                Log.Error("显示托盘通知失败", ex);
            }
        }

        private void ExitApplication()
        {
            if (_exiting)
                return;

            _exiting = true;
            Log.Info("用户退出程序");

            _service.StatusChanged -= OnStatusChanged;
            _service.AutoSwitched -= OnAutoSwitched;
            _service.OperationFailed -= OnOperationFailed;
            _service.Dispose();

            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _menu.Dispose();

            _mainForm.AllowClose = true;
            _mainForm.Close();
            _mainForm.Dispose();

            _formIcon.Dispose();
            _trayIdleIcon.Dispose();
            _trayJpIcon.Dispose();
            _trayUsIcon.Dispose();

            ExitThread();
        }
    }
}
