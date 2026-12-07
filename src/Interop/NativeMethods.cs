using System;
using System.Runtime.InteropServices;
using System.Text;

namespace KeyboardLayoutChanger
{
    internal static class NativeMethods
    {
        public const int WM_DEVICECHANGE = 0x0219;
        public const int WM_SETTINGCHANGE = 0x001A;
        public const int WM_SYSCOMMAND = 0x0112;
        public const int SC_MINIMIZE = 0xF020;

        public const int DBT_DEVICEARRIVAL = 0x8000;
        public const int DBT_DEVICEREMOVECOMPLETE = 0x8004;
        public const int DBT_DEVNODES_CHANGED = 0x0007;
        public const int DBT_DEVTYP_DEVICEINTERFACE = 0x00000005;
        public const uint DEVICE_NOTIFY_WINDOW_HANDLE = 0x00000000;

        public const uint SPI_GETDEFAULTINPUTLANG = 0x0059;
        public const uint SPI_SETDEFAULTINPUTLANG = 0x005A;
        public const uint SPIF_UPDATEINIFILE = 0x01;
        public const uint SPIF_SENDCHANGE = 0x02;

        public const uint WM_INPUTLANGCHANGEREQUEST = 0x0050;
        public const uint KLF_ACTIVATE = 0x00000001;

        public static readonly IntPtr HWND_BROADCAST = new IntPtr(0xFFFF);

        public static readonly Guid GuidDevInterfaceKeyboard =
            new Guid("884B96C3-56EF-11D1-BC8C-00A0C91405DD");

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr LoadKeyboardLayout(string pwszKLID, uint flags);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnloadKeyboardLayout(IntPtr hkl);

        [DllImport("user32.dll")]
        public static extern IntPtr GetKeyboardLayout(uint idThread);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern int GetKeyboardLayoutList(int nBuff, [Out] IntPtr[] lpList);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr ActivateKeyboardLayout(IntPtr hkl, uint flags);

        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SystemParametersInfo_Get(uint uiAction, uint uiParam, out IntPtr pvParam, uint fWinIni);

        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SystemParametersInfo_Set(uint uiAction, uint uiParam, ref IntPtr pvParam, uint fWinIni);

        public static bool GetDefaultInputLanguage(out IntPtr hkl)
        {
            return SystemParametersInfo_Get(SPI_GETDEFAULTINPUTLANG, 0, out hkl, 0);
        }

        public static bool SetDefaultInputLanguage(IntPtr hkl)
        {
            IntPtr value = hkl;
            if (SystemParametersInfo_Set(SPI_SETDEFAULTINPUTLANG, 0, ref value, SPIF_SENDCHANGE))
                return true;

            // Some systems reject SPIF_UPDATEINIFILE for input languages. The layout is
            // still applied in memory and the application re-applies it on every start.
            value = hkl;
            return SystemParametersInfo_Set(SPI_SETDEFAULTINPUTLANG, 0, ref value, 0);
        }

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr RegisterDeviceNotification(IntPtr hRecipient, ref DevBroadcastDeviceInterface filter, uint flags);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnregisterDeviceNotification(IntPtr handle);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int RegisterWindowMessage(string message);

        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int attributeValue, int attributeSize);

        [DllImport("kernel32.dll")]
        public static extern bool AttachConsole(uint processId);

        [DllImport("kernel32.dll")]
        public static extern bool AllocConsole();

        [StructLayout(LayoutKind.Sequential)]
        public struct DevBroadcastDeviceInterface
        {
            public int Size;
            public int DeviceType;
            public int Reserved;
            public Guid ClassGuid;
        }
    }
}
