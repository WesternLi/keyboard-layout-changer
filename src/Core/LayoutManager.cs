using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;

namespace KeyboardLayoutChanger
{
    internal sealed class LayoutManager
    {
        private const string JapaneseKlid = "00000411";
        private const string UsKlid = "00000409";
        private const ushort JapaneseLanguageId = 0x0411;
        private const ushort UsLanguageId = 0x0409;

        private IntPtr _japaneseHkl;
        private IntPtr _usHkl;

        public LayoutManager()
        {
            ReloadLayouts();
        }

        public bool JapaneseAvailable => _japaneseHkl != IntPtr.Zero;
        public bool UsAvailable => _usHkl != IntPtr.Zero;
        public string JapaneseError { get; private set; }
        public string UsError { get; private set; }

        public void ReloadLayouts()
        {
            JapaneseError = null;
            UsError = null;

            _japaneseHkl = LoadExact(JapaneseKlid, JapaneseLanguageId, out string jpError);
            if (_japaneseHkl == IntPtr.Zero)
            {
                JapaneseError = string.IsNullOrWhiteSpace(jpError)
                    ? "未安装日式键盘布局"
                    : jpError;
            }

            _usHkl = LoadExact(UsKlid, UsLanguageId, out string usError);
            if (_usHkl == IntPtr.Zero)
            {
                UsError = string.IsNullOrWhiteSpace(usError)
                    ? "未安装美式键盘布局"
                    : usError;
            }

            Log.Info("布局加载：日式=" + (_japaneseHkl != IntPtr.Zero ? "可用" : "不可用") +
                     "，美式=" + (_usHkl != IntPtr.Zero ? "可用" : "不可用"));
        }

        public IntPtr GetHkl(LayoutTarget target)
        {
            return target == LayoutTarget.Japanese ? _japaneseHkl : _usHkl;
        }

        public LayoutTarget? GetDefaultTarget()
        {
            IntPtr hkl;
            if (!NativeMethods.GetDefaultInputLanguage(out hkl) || hkl == IntPtr.Zero)
                return null;
            return ClassifyLanguage(LanguageIdOf(hkl));
        }

        public string GetDefaultLayoutName()
        {
            IntPtr hkl;
            if (!NativeMethods.GetDefaultInputLanguage(out hkl) || hkl == IntPtr.Zero)
                return "未知布局";

            ushort languageId = LanguageIdOf(hkl);
            LayoutTarget? target = ClassifyLanguage(languageId);
            if (target.HasValue)
                return LayoutNames.Display(target.Value);

            try
            {
                var culture = CultureInfo.GetCultureInfo(languageId);
                return culture.DisplayName + "（其他布局）";
            }
            catch
            {
                return "其他布局（0x" + languageId.ToString("X4") + "）";
            }
        }

        public LayoutTarget? GetForegroundTarget()
        {
            IntPtr foreground = NativeMethods.GetForegroundWindow();
            if (foreground == IntPtr.Zero)
                return null;

            uint pid;
            uint threadId = NativeMethods.GetWindowThreadProcessId(foreground, out pid);
            if (threadId == 0)
                return null;

            return ClassifyLanguage(LanguageIdOf(NativeMethods.GetKeyboardLayout(threadId)));
        }

        public bool TrySwitch(LayoutTarget target, out string error)
        {
            error = null;
            IntPtr hkl = GetHkl(target);
            if (hkl == IntPtr.Zero)
            {
                error = target == LayoutTarget.Japanese
                    ? (JapaneseError ?? "日式键盘布局不可用")
                    : (UsError ?? "美式键盘布局不可用");
                return false;
            }

            try
            {
                if (!NativeMethods.SetDefaultInputLanguage(hkl))
                {
                    error = "Windows 拒绝设置默认输入语言：" +
                            new Win32Exception(Marshal.GetLastWin32Error()).Message;
                    return false;
                }
                IntPtr foreground = NativeMethods.GetForegroundWindow();
                if (foreground != IntPtr.Zero)
                {
                    NativeMethods.PostMessage(
                        foreground,
                        NativeMethods.WM_INPUTLANGCHANGEREQUEST,
                        IntPtr.Zero,
                        hkl);
                }

                NativeMethods.ActivateKeyboardLayout(hkl, 0);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                Log.Error("切换键盘布局失败", ex);
                return false;
            }
        }

        private static IntPtr LoadExact(string klid, ushort languageId, out string error)
        {
            error = null;
            try
            {
                IntPtr hkl = NativeMethods.LoadKeyboardLayout(klid, 0);
                if (hkl != IntPtr.Zero)
                    return hkl;

                int code = Marshal.GetLastWin32Error();
                error = "LoadKeyboardLayout 失败（错误 " + code + "）：" +
                        new Win32Exception(code).Message;

                // Fall back to an already-loaded layout with the same language.
                foreach (IntPtr loaded in GetLoadedLayouts())
                {
                    if (LanguageIdOf(loaded) == languageId)
                        return loaded;
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
            }
            return IntPtr.Zero;
        }

        private static IEnumerable<IntPtr> GetLoadedLayouts()
        {
            int count = NativeMethods.GetKeyboardLayoutList(0, null);
            if (count <= 0)
                return new IntPtr[0];

            var layouts = new IntPtr[count];
            int actual = NativeMethods.GetKeyboardLayoutList(count, layouts);
            if (actual <= 0)
                return new IntPtr[0];
            if (actual < count)
                Array.Resize(ref layouts, actual);
            return layouts;
        }

        private static ushort LanguageIdOf(IntPtr hkl)
        {
            return (ushort)(hkl.ToInt64() & 0xFFFF);
        }

        private static LayoutTarget? ClassifyLanguage(ushort languageId)
        {
            if (languageId == JapaneseLanguageId)
                return LayoutTarget.Japanese;
            if (languageId == UsLanguageId)
                return LayoutTarget.Us;
            return null;
        }
    }
}
