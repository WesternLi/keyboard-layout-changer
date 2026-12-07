using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace KeyboardLayoutChanger
{
    internal sealed class DeviceNotificationWindow : NativeWindow, IDisposable
    {
        private IntPtr _notificationHandle;
        private bool _disposed;

        public DeviceNotificationWindow()
        {
            var cp = new CreateParams
            {
                Caption = "KeyboardLayoutChanger.DeviceWatcher",
                X = 0,
                Y = 0,
                Width = 0,
                Height = 0,
                Style = unchecked((int)0x80000000) // WS_POPUP, hidden because WS_VISIBLE is not set
            };
            CreateHandle(cp);

            var filter = new NativeMethods.DevBroadcastDeviceInterface
            {
                Size = Marshal.SizeOf(typeof(NativeMethods.DevBroadcastDeviceInterface)),
                DeviceType = NativeMethods.DBT_DEVTYP_DEVICEINTERFACE,
                ClassGuid = NativeMethods.GuidDevInterfaceKeyboard
            };

            _notificationHandle = NativeMethods.RegisterDeviceNotification(
                Handle, ref filter, NativeMethods.DEVICE_NOTIFY_WINDOW_HANDLE);

            if (_notificationHandle == IntPtr.Zero)
            {
                Log.Error("注册键盘设备通知失败，将使用轮询检测（错误 " +
                          Marshal.GetLastWin32Error() + "）");
            }
        }

        public event EventHandler DeviceChanged;

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_DEVICECHANGE)
            {
                int eventType = m.WParam.ToInt32();
                if (eventType == NativeMethods.DBT_DEVNODES_CHANGED ||
                    eventType == NativeMethods.DBT_DEVICEARRIVAL ||
                    eventType == NativeMethods.DBT_DEVICEREMOVECOMPLETE)
                {
                    DeviceChanged?.Invoke(this, EventArgs.Empty);
                }
            }

            base.WndProc(ref m);
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;

            if (_notificationHandle != IntPtr.Zero)
            {
                NativeMethods.UnregisterDeviceNotification(_notificationHandle);
                _notificationHandle = IntPtr.Zero;
            }

            DestroyHandle();
        }
    }
}
