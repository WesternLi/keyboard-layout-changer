using System;
using System.Drawing;
using System.IO;
using System.Reflection;

namespace KeyboardLayoutChanger
{
    internal static class AppIcons
    {
        private const string ResourcePrefix = "KeyboardLayoutChanger.";

        public static Icon LoadLarge(string fileName)
        {
            return Load(fileName, Size.Empty);
        }

        public static Icon LoadTray(string fileName)
        {
            return Load(fileName, System.Windows.Forms.SystemInformation.SmallIconSize);
        }

        private static Icon Load(string fileName, Size size)
        {
            try
            {
                Assembly assembly = Assembly.GetExecutingAssembly();
                using (Stream stream = assembly.GetManifestResourceStream(ResourcePrefix + fileName))
                {
                    if (stream == null)
                        return (Icon)SystemIcons.Application.Clone();

                    return size.IsEmpty ? new Icon(stream) : new Icon(stream, size);
                }
            }
            catch (Exception ex)
            {
                Log.Error("加载图标失败：" + fileName, ex);
                return (Icon)SystemIcons.Application.Clone();
            }
        }
    }
}
