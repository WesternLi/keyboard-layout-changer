using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace KeyboardLayoutChanger
{
    internal sealed class MainForm : Form
    {
        private static readonly Color BackgroundColor = Color.FromArgb(243, 245, 249);
        private static readonly Color CardColor = Color.White;
        private static readonly Color BorderColor = Color.FromArgb(229, 231, 235);
        private static readonly Color TextColor = Color.FromArgb(31, 41, 55);
        private static readonly Color MutedColor = Color.FromArgb(107, 114, 128);
        private static readonly Color AccentColor = Color.FromArgb(37, 99, 235);
        private static readonly Color SuccessColor = Color.FromArgb(22, 163, 74);
        private static readonly Color WarningColor = Color.FromArgb(234, 88, 12);

        private readonly Label _sceneValue;
        private readonly Label _targetValue;
        private readonly Label _defaultValue;
        private readonly Label _modeBadge;
        private readonly Panel _deviceList;
        private readonly Label _deviceCount;
        private readonly CheckBox _autoCheck;
        private readonly CheckBox _notifyCheck;
        private readonly CheckBox _startupCheck;
        private readonly Label _hintLabel;
        private readonly LinkLabel _layoutWarningLink;
        private readonly Button _applyButton;
        private readonly Button _hideButton;
        private string _deviceSignature;
        private bool _suppressEvents;

        public MainForm(AutoSwitchService service, Icon appIcon, bool startupEnabled)
        {
            Text = "键盘布局自动切换";
            Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point);
            BackColor = BackgroundColor;
            ForeColor = TextColor;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);
            ClientSize = new Size(496, 580);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = true;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = true;
            Icon = appIcon;
            DoubleBuffered = true;

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                BackColor = BackgroundColor,
                Padding = new Padding(16, 14, 16, 14),
                ColumnCount = 1,
                RowCount = 5
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 142F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 154F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 134F));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            Controls.Add(root);

            root.Controls.Add(BuildHeader(), 0, 0);
            root.Controls.Add(BuildStatusCard(), 0, 1);
            root.Controls.Add(BuildDevicesCard(), 0, 2);
            root.Controls.Add(BuildSettingsCard(), 0, 3);
            root.Controls.Add(BuildFooter(), 0, 4);

            _sceneValue = (Label)Controls.Find("SceneValue", true)[0];
            _targetValue = (Label)Controls.Find("TargetValue", true)[0];
            _defaultValue = (Label)Controls.Find("DefaultValue", true)[0];
            _modeBadge = (Label)Controls.Find("ModeBadge", true)[0];
            _deviceList = (Panel)Controls.Find("DeviceList", true)[0];
            _deviceCount = (Label)Controls.Find("DeviceCount", true)[0];
            _autoCheck = (CheckBox)Controls.Find("AutoCheck", true)[0];
            _notifyCheck = (CheckBox)Controls.Find("NotifyCheck", true)[0];
            _startupCheck = (CheckBox)Controls.Find("StartupCheck", true)[0];
            _hintLabel = (Label)Controls.Find("HintLabel", true)[0];
            _layoutWarningLink = (LinkLabel)Controls.Find("LayoutWarning", true)[0];
            _applyButton = (Button)Controls.Find("ApplyButton", true)[0];
            _hideButton = (Button)Controls.Find("HideButton", true)[0];

            _autoCheck.Checked = service.AutoSwitchEnabled;
            _notifyCheck.Checked = service.ShowNotifications;
            _startupCheck.Checked = startupEnabled;

            _autoCheck.CheckedChanged += OnAutoCheckChanged;
            _notifyCheck.CheckedChanged += OnNotifyCheckChanged;
            _startupCheck.CheckedChanged += OnStartupCheckChanged;
            _applyButton.Click += OnApplyClick;
            _hideButton.Click += (s, e) => HideToTray();
            _layoutWarningLink.LinkClicked += OnLayoutSettingsClick;

            HandleCreated += OnHandleCreated;
            Resize += OnFormResize;
            FormClosing += OnFormClosing;

            var handle = Handle; // ensure the form can receive the single-instance broadcast
        }

        public event Action<bool> AutoSwitchEnabledChanged;
        public event Action<bool> NotificationsEnabledChanged;
        public event Action<bool> StartWithWindowsChanged;
        public event Action ApplyNowRequested;
        public event Action HideToTrayHintRequested;

        public bool AllowClose { get; set; }

        public void UpdateStatus(AppStatus status)
        {
            if (status == null)
                return;

            _suppressEvents = true;
            _autoCheck.Checked = status.AutoSwitchEnabled;
            _notifyCheck.Checked = status.ShowNotifications;
            _suppressEvents = false;

            _sceneValue.Text = status.Keyboards.SceneText;
            _targetValue.Text = status.DesiredTarget.HasValue
                ? LayoutNames.Display(status.DesiredTarget.Value)
                : "—";
            _defaultValue.Text = status.DefaultLayoutName;

            if (status.AutoSwitchEnabled)
            {
                _modeBadge.Text = "自动切换已启用";
                _modeBadge.BackColor = Color.FromArgb(220, 252, 231);
                _modeBadge.ForeColor = SuccessColor;
            }
            else
            {
                _modeBadge.Text = "自动切换已暂停";
                _modeBadge.BackColor = Color.FromArgb(243, 244, 246);
                _modeBadge.ForeColor = MutedColor;
            }

            bool warning = !status.JapaneseAvailable;
            _layoutWarningLink.Visible = warning;
            _hintLabel.Visible = !warning;
            if (warning)
            {
                _layoutWarningLink.Text = "日式键盘布局不可用，点此前往设置 →";
                _layoutWarningLink.Tag = status.JapaneseError;
            }

            _deviceCount.Text = status.Keyboards.Devices.Count == 0
                ? "0 个设备"
                : status.Keyboards.Devices.Count + " 个设备";

            if (!string.Equals(_deviceSignature, status.Keyboards.Signature, StringComparison.Ordinal))
            {
                _deviceSignature = status.Keyboards.Signature;
                RebuildDeviceList(status.Keyboards);
            }
        }

        public void ShowSwitchError(string message)
        {
            MessageBox.Show(this, message, "键盘布局切换失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        public void ShowFromTray()
        {
            if (!Visible)
                Show();

            if (WindowState == FormWindowState.Minimized)
                WindowState = FormWindowState.Normal;

            ShowInTaskbar = true;
            Activate();
            BringToFront();
        }

        public void HideToTray()
        {
            Hide();
            HideToTrayHintRequested?.Invoke();
        }

        public void SetStartupChecked(bool enabled)
        {
            _suppressEvents = true;
            _startupCheck.Checked = enabled;
            _suppressEvents = false;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Program.ShowWindowMessage)
            {
                ShowFromTray();
                return;
            }

            if (m.Msg == NativeMethods.WM_SYSCOMMAND &&
                (m.WParam.ToInt32() & 0xFFF0) == NativeMethods.SC_MINIMIZE)
            {
                HideToTray();
                return;
            }

            base.WndProc(ref m);
        }

        private Control BuildHeader()
        {
            var panel = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) };

            var iconBox = new PictureBox
            {
                Image = Icon != null ? Icon.ToBitmap() : null,
                SizeMode = PictureBoxSizeMode.Zoom,
                Location = new Point(0, 6),
                Size = new Size(38, 38)
            };
            panel.Controls.Add(iconBox);

            var title = new Label
            {
                Text = "键盘布局自动切换",
                Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Bold, GraphicsUnit.Point),
                ForeColor = TextColor,
                AutoSize = true,
                Location = new Point(50, 2)
            };
            panel.Controls.Add(title);

            var subtitle = new Label
            {
                Text = "内置键盘 → 日式布局  ·  外接键盘 → 美式 QWERTY",
                Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Regular, GraphicsUnit.Point),
                ForeColor = MutedColor,
                AutoSize = true,
                Location = new Point(52, 34)
            };
            panel.Controls.Add(subtitle);
            return panel;
        }

        private Control BuildStatusCard()
        {
            var card = CreateCard("运行状态");

            var badge = new Label
            {
                Name = "ModeBadge",
                Text = "自动切换已启用",
                Font = new Font("Microsoft YaHei UI", 8F, FontStyle.Bold, GraphicsUnit.Point),
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = Color.FromArgb(220, 252, 231),
                ForeColor = SuccessColor,
                Location = new Point(330, 12),
                Size = new Size(118, 22)
            };
            card.Controls.Add(badge);

            var grid = new TableLayoutPanel
            {
                ColumnCount = 2,
                RowCount = 3,
                Location = new Point(14, 42),
                Size = new Size(434, 88),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = Color.Transparent
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 102F));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            for (int i = 0; i < 3; i++)
                grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));

            AddKeyValueRow(grid, 0, "当前场景", out Label sceneValue, "SceneValue");
            AddKeyValueRow(grid, 1, "目标布局", out Label targetValue, "TargetValue");
            AddKeyValueRow(grid, 2, "系统默认布局", out Label defaultValue, "DefaultValue");

            card.Controls.Add(grid);
            return card;
        }

        private Control BuildDevicesCard()
        {
            var card = CreateCard("已连接的键盘");

            var count = new Label
            {
                Name = "DeviceCount",
                Text = "0 个设备",
                Font = new Font("Microsoft YaHei UI", 8F, FontStyle.Regular, GraphicsUnit.Point),
                ForeColor = MutedColor,
                AutoSize = true,
                Location = new Point(390, 14)
            };
            card.Controls.Add(count);

            var list = new Panel
            {
                Name = "DeviceList",
                Location = new Point(10, 40),
                Size = new Size(442, 102),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = Color.FromArgb(249, 250, 251),
                AutoScroll = true,
                Padding = new Padding(0, 0, 0, 0)
            };
            card.Controls.Add(list);
            return card;
        }

        private Control BuildSettingsCard()
        {
            var card = CreateCard("选项");

            card.Controls.Add(CreateCheckBox("AutoCheck", "启用自动切换", 42));
            card.Controls.Add(CreateCheckBox("NotifyCheck", "切换布局时显示通知", 72));
            card.Controls.Add(CreateCheckBox("StartupCheck", "开机时自动启动（最小化到托盘）", 102));
            return card;
        }

        private Control BuildFooter()
        {
            var panel = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 0) };

            var warning = new LinkLabel
            {
                Name = "LayoutWarning",
                Text = "日式键盘布局不可用，点此前往设置 →",
                Font = new Font("Microsoft YaHei UI", 8F, FontStyle.Regular, GraphicsUnit.Point),
                LinkColor = WarningColor,
                ActiveLinkColor = WarningColor,
                VisitedLinkColor = WarningColor,
                AutoSize = true,
                Visible = false,
                Location = new Point(0, 34),
                MaximumSize = new Size(230, 0),
                UseCompatibleTextRendering = true
            };
            panel.Controls.Add(warning);

            var hint = new Label
            {
                Name = "HintLabel",
                Text = "关闭或最小化窗口后，程序会继续在托盘运行。",
                Font = new Font("Microsoft YaHei UI", 8F, FontStyle.Regular, GraphicsUnit.Point),
                ForeColor = MutedColor,
                AutoSize = true,
                Location = new Point(0, 38)
            };
            panel.Controls.Add(hint);

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                Width = 222,
                Height = 58,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                Padding = new Padding(0, 12, 0, 0),
                BackColor = Color.Transparent
            };

            var hideButton = new Button
            {
                Name = "HideButton",
                Text = "隐藏到托盘",
                Size = new Size(108, 34),
                FlatStyle = FlatStyle.Flat,
                BackColor = AccentColor,
                ForeColor = Color.White,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 0, 0)
            };
            hideButton.FlatAppearance.BorderSize = 0;
            buttons.Controls.Add(hideButton);

            var applyButton = new Button
            {
                Name = "ApplyButton",
                Text = "立即应用",
                Size = new Size(94, 34),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.White,
                ForeColor = TextColor,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 10, 0)
            };
            applyButton.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            buttons.Controls.Add(applyButton);

            panel.Controls.Add(buttons);
            return panel;
        }

        private Panel CreateCard(string title)
        {
            var card = new BorderPanel
            {
                Dock = DockStyle.Fill,
                BackColor = CardColor,
                Margin = new Padding(0, 0, 0, 10),
                Padding = new Padding(0)
            };

            var heading = new Label
            {
                Text = title,
                Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold, GraphicsUnit.Point),
                ForeColor = TextColor,
                AutoSize = true,
                Location = new Point(14, 12)
            };
            card.Controls.Add(heading);
            return card;
        }

        private static CheckBox CreateCheckBox(string name, string text, int y)
        {
            return new CheckBox
            {
                Name = name,
                Text = text,
                Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point),
                ForeColor = TextColor,
                AutoSize = true,
                Location = new Point(14, y),
                Cursor = Cursors.Hand,
                FlatStyle = FlatStyle.System
            };
        }

        private static void AddKeyValueRow(TableLayoutPanel grid, int row, string key, out Label value, string name)
        {
            var keyLabel = new Label
            {
                Text = key,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = MutedColor,
                Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Regular, GraphicsUnit.Point),
                Margin = new Padding(0)
            };
            value = new Label
            {
                Name = name,
                Text = "—",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = TextColor,
                Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold, GraphicsUnit.Point),
                AutoEllipsis = true,
                Margin = new Padding(0)
            };
            grid.Controls.Add(keyLabel, 0, row);
            grid.Controls.Add(value, 1, row);
        }

        private void RebuildDeviceList(KeyboardSnapshot snapshot)
        {
            _deviceList.SuspendLayout();
            _deviceList.Controls.Clear();

            if (snapshot.Devices.Count == 0)
            {
                var empty = new Label
                {
                    Text = "未检测到键盘设备",
                    ForeColor = MutedColor,
                    Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point),
                    TextAlign = ContentAlignment.MiddleCenter,
                    Dock = DockStyle.Fill
                };
                _deviceList.Controls.Add(empty);
            }
            else
            {
                int y = 4;
                foreach (KeyboardDeviceInfo device in snapshot.Devices)
                {
                    Panel row = BuildDeviceRow(device);
                    row.Location = new Point(6, y);
                    row.Width = Math.Max(400, _deviceList.ClientSize.Width - 12);
                    row.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
                    _deviceList.Controls.Add(row);
                    y += row.Height + 2;
                }
            }

            _deviceList.ResumeLayout();
        }

        private Panel BuildDeviceRow(KeyboardDeviceInfo device)
        {
            Color color;
            if (device.Kind == KeyboardKind.Internal)
                color = AccentColor;
            else if (device.Kind == KeyboardKind.External)
                color = WarningColor;
            else
                color = Color.FromArgb(156, 163, 175);

            var row = new Panel
            {
                Height = 42,
                BackColor = Color.White,
                Margin = new Padding(0)
            };

            var tag = new Label
            {
                Text = device.KindLabel,
                ForeColor = color,
                Font = new Font("Microsoft YaHei UI", 8F, FontStyle.Bold, GraphicsUnit.Point),
                TextAlign = ContentAlignment.MiddleLeft,
                Location = new Point(8, 4),
                Size = new Size(48, 18)
            };
            row.Controls.Add(tag);

            var bullet = new Label
            {
                Text = "●",
                ForeColor = color,
                Font = new Font("Microsoft YaHei UI", 7F, FontStyle.Regular, GraphicsUnit.Point),
                Location = new Point(-2, 6),
                Size = new Size(14, 14)
            };
            row.Controls.Add(bullet);

            var name = new Label
            {
                Text = device.Name,
                ForeColor = TextColor,
                Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point),
                AutoEllipsis = true,
                Location = new Point(60, 3),
                Size = new Size(row.Width - 68, 20),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            row.Controls.Add(name);

            var id = new Label
            {
                Text = device.InstanceId,
                ForeColor = Color.FromArgb(156, 163, 175),
                Font = new Font("Consolas", 7.5F, FontStyle.Regular, GraphicsUnit.Point),
                AutoEllipsis = true,
                Location = new Point(60, 22),
                Size = new Size(row.Width - 68, 16),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            row.Controls.Add(id);

            var divider = new Panel
            {
                BackColor = Color.FromArgb(243, 244, 246),
                Height = 1,
                Dock = DockStyle.Bottom
            };
            row.Controls.Add(divider);
            return row;
        }

        private void OnAutoCheckChanged(object sender, EventArgs e)
        {
            if (_suppressEvents)
                return;
            AutoSwitchEnabledChanged?.Invoke(_autoCheck.Checked);
        }

        private void OnNotifyCheckChanged(object sender, EventArgs e)
        {
            if (_suppressEvents)
                return;
            NotificationsEnabledChanged?.Invoke(_notifyCheck.Checked);
        }

        private void OnStartupCheckChanged(object sender, EventArgs e)
        {
            if (_suppressEvents)
                return;
            StartWithWindowsChanged?.Invoke(_startupCheck.Checked);
        }

        private void OnApplyClick(object sender, EventArgs e)
        {
            ApplyNowRequested?.Invoke();
        }

        private void OnLayoutSettingsClick(object sender, LinkLabelLinkClickedEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo("ms-settings:regionlanguage") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Log.Error("打开语言设置失败", ex);
                MessageBox.Show(this, "无法打开 Windows 语言设置。", "提示",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void OnFormResize(object sender, EventArgs e)
        {
            if (WindowState == FormWindowState.Minimized)
                HideToTray();
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (AllowClose)
                return;

            e.Cancel = true;
            HideToTray();
        }

        private void OnHandleCreated(object sender, EventArgs e)
        {
            try
            {
                int preference = 2; // DWMWCP_ROUND
                NativeMethods.DwmSetWindowAttribute(Handle, 33, ref preference, sizeof(int));
            }
            catch
            {
                // Windows 10 and older do not support this attribute.
            }
        }

        private sealed class BorderPanel : Panel
        {
            public BorderPanel()
            {
                SetStyle(ControlStyles.ResizeRedraw, true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                if (Width <= 0 || Height <= 0)
                    return;

                using (var pen = new Pen(BorderColor))
                    e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            }
        }
    }
}
