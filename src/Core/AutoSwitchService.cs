using System;
using System.Windows.Forms;

namespace KeyboardLayoutChanger
{
    internal sealed class AppStatus
    {
        public AppStatus(KeyboardSnapshot keyboards, LayoutTarget? defaultTarget,
            string defaultLayoutName, bool autoSwitchEnabled, bool showNotifications,
            bool japaneseAvailable, string japaneseError)
        {
            Keyboards = keyboards;
            DefaultTarget = defaultTarget;
            DefaultLayoutName = defaultLayoutName;
            AutoSwitchEnabled = autoSwitchEnabled;
            ShowNotifications = showNotifications;
            JapaneseAvailable = japaneseAvailable;
            JapaneseError = japaneseError;
        }

        public KeyboardSnapshot Keyboards { get; }
        public LayoutTarget? DesiredTarget => Keyboards.DesiredTarget;
        public LayoutTarget? DefaultTarget { get; }
        public string DefaultLayoutName { get; }
        public bool AutoSwitchEnabled { get; }
        public bool ShowNotifications { get; }
        public bool JapaneseAvailable { get; }
        public string JapaneseError { get; }
    }

    internal sealed class StatusChangedEventArgs : EventArgs
    {
        public StatusChangedEventArgs(AppStatus status) { Status = status; }
        public AppStatus Status { get; }
    }

    internal sealed class AutoSwitchedEventArgs : EventArgs
    {
        public AutoSwitchedEventArgs(LayoutTarget target, string trigger)
        {
            Target = target;
            Trigger = trigger;
        }
        public LayoutTarget Target { get; }
        public string Trigger { get; }
    }

    internal sealed class AutoSwitchFailedEventArgs : EventArgs
    {
        public AutoSwitchFailedEventArgs(string message, bool automatic)
        {
            Message = message;
            Automatic = automatic;
        }
        public string Message { get; }
        public bool Automatic { get; }
    }

    internal sealed class AutoSwitchService : IDisposable
    {
        private readonly AppSettings _settings;
        private readonly KeyboardDetector _detector = new KeyboardDetector();
        private readonly LayoutManager _layouts = new LayoutManager();
        private readonly Timer _deviceDebounce;
        private readonly Timer _pollTimer;
        private DeviceNotificationWindow _deviceWindow;
        private KeyboardSnapshot _keyboards = new KeyboardSnapshot(null);
        private string _lastDefaultLayout;
        private bool _started;
        private bool _disposed;

        public AutoSwitchService(AppSettings settings)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));

            _deviceDebounce = new Timer { Interval = 800 };
            _deviceDebounce.Tick += OnDeviceDebounceTick;

            _pollTimer = new Timer { Interval = 3000 };
            _pollTimer.Tick += OnPollTick;
        }

        public event EventHandler<StatusChangedEventArgs> StatusChanged;
        public event EventHandler<AutoSwitchedEventArgs> AutoSwitched;
        public event EventHandler<AutoSwitchFailedEventArgs> OperationFailed;

        public bool AutoSwitchEnabled
        {
            get => _settings.AutoSwitchEnabled;
            set => _settings.AutoSwitchEnabled = value;
        }

        public bool ShowNotifications
        {
            get => _settings.ShowNotifications;
            set => _settings.ShowNotifications = value;
        }

        public AppStatus CurrentStatus { get; private set; }

        public void Start()
        {
            if (_started)
                return;
            _started = true;

            try
            {
                _deviceWindow = new DeviceNotificationWindow();
                _deviceWindow.DeviceChanged += OnDeviceChanged;
            }
            catch (Exception ex)
            {
                Log.Error("创建设备通知监听失败，将仅使用轮询", ex);
                _deviceWindow = null;
            }

            _pollTimer.Start();
            EvaluateTopology("startup", notify: true, forceSwitch: true);
        }

        public bool ApplyCurrentScenario(out string error)
        {
            error = null;
            LayoutTarget? desired = _keyboards.DesiredTarget;
            if (!desired.HasValue)
            {
                error = "当前没有可用的键盘场景";
                return false;
            }

            if (!_layouts.TrySwitch(desired.Value, out error))
                return false;

            RaiseStatus();
            return true;
        }

        public bool SwitchManually(LayoutTarget target, out string error)
        {
            if (!_layouts.TrySwitch(target, out error))
                return false;

            RaiseStatus();
            return true;
        }

        public void SetAutoSwitchEnabled(bool enabled)
        {
            if (_settings.AutoSwitchEnabled == enabled)
                return;

            _settings.AutoSwitchEnabled = enabled;
            Log.Info("自动切换已" + (enabled ? "启用" : "暂停"));

            if (enabled)
                ApplyDesired("enable", notify: false);

            RaiseStatus();
        }

        public void SetShowNotifications(bool enabled)
        {
            _settings.ShowNotifications = enabled;
            RaiseStatus();
        }

        public void Refresh()
        {
            EvaluateTopology("manual-refresh", notify: false, forceSwitch: false);
        }

        private void OnDeviceChanged(object sender, EventArgs e)
        {
            _deviceDebounce.Stop();
            _deviceDebounce.Start();
        }

        private void OnDeviceDebounceTick(object sender, EventArgs e)
        {
            _deviceDebounce.Stop();
            EvaluateTopology("device-change", notify: true, forceSwitch: false);
        }

        private void OnPollTick(object sender, EventArgs e)
        {
            try
            {
                KeyboardSnapshot latest = _detector.Detect();
                if (!string.Equals(latest.Signature, _keyboards.Signature, StringComparison.Ordinal))
                {
                    Log.Info("轮询检测到键盘设备变化");
                    EvaluateTopology("poll", notify: true, forceSwitch: false);
                    return;
                }

                string defaultLayout = _layouts.GetDefaultLayoutName();
                if (!string.Equals(defaultLayout, _lastDefaultLayout, StringComparison.Ordinal))
                {
                    _lastDefaultLayout = defaultLayout;
                    RaiseStatus();
                }
            }
            catch (Exception ex)
            {
                Log.Error("轮询键盘设备失败", ex);
            }
        }

        private void EvaluateTopology(string trigger, bool notify, bool forceSwitch)
        {
            try
            {
                KeyboardSnapshot latest = _detector.Detect();
                bool changed = !string.Equals(latest.Signature, _keyboards.Signature, StringComparison.Ordinal);
                _keyboards = latest;

                Log.Info("检测到 " + _keyboards.Devices.Count + " 个键盘设备：" + _keyboards.SceneText);

                if (!forceSwitch && !changed)
                {
                    RaiseStatus();
                    return;
                }

                if (_settings.AutoSwitchEnabled)
                    ApplyDesired(trigger, notify);
                else
                    RaiseStatus();
            }
            catch (Exception ex)
            {
                Log.Error("评估键盘设备失败", ex);
                RaiseStatus();
            }
        }

        private void ApplyDesired(string trigger, bool notify)
        {
            LayoutTarget? desired = _keyboards.DesiredTarget;
            if (!desired.HasValue)
            {
                RaiseStatus();
                return;
            }

            LayoutTarget? currentDefault = _layouts.GetDefaultTarget();
            LayoutTarget? currentForeground = _layouts.GetForegroundTarget();
            bool needsSwitch = currentDefault != desired ||
                               (currentForeground.HasValue && currentForeground != desired);

            if (!needsSwitch)
            {
                RaiseStatus();
                return;
            }

            if (_layouts.TrySwitch(desired.Value, out string error))
            {
                Log.Info("自动切换到 " + LayoutNames.Display(desired.Value) + "（" + trigger + "）");
                RaiseStatus();

                if (notify && _settings.ShowNotifications)
                    AutoSwitched?.Invoke(this, new AutoSwitchedEventArgs(desired.Value, trigger));
            }
            else
            {
                Log.Error("自动切换布局失败：" + error);
                RaiseStatus();
                OperationFailed?.Invoke(this, new AutoSwitchFailedEventArgs(error, automatic: true));
            }
        }

        private void RaiseStatus()
        {
            string defaultLayout = _layouts.GetDefaultLayoutName();
            _lastDefaultLayout = defaultLayout;

            LayoutTarget? defaultTarget = _layouts.GetDefaultTarget();
            var status = new AppStatus(
                _keyboards,
                defaultTarget,
                defaultLayout,
                _settings.AutoSwitchEnabled,
                _settings.ShowNotifications,
                _layouts.JapaneseAvailable,
                _layouts.JapaneseError);

            CurrentStatus = status;
            StatusChanged?.Invoke(this, new StatusChangedEventArgs(status));
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;

            _deviceDebounce.Stop();
            _pollTimer.Stop();
            _deviceDebounce.Dispose();
            _pollTimer.Dispose();

            if (_deviceWindow != null)
            {
                _deviceWindow.DeviceChanged -= OnDeviceChanged;
                _deviceWindow.Dispose();
                _deviceWindow = null;
            }
        }
    }
}
