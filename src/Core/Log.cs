using System;
using System.IO;
using System.Text;

namespace KeyboardLayoutChanger
{
    internal static class Log
    {
        private static readonly object Sync = new object();
        private static string _path;

        public static string LogPath
        {
            get
            {
                if (_path == null)
                {
                    string dir = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "KeyboardLayoutChanger");
                    _path = Path.Combine(dir, "app.log");
                }
                return _path;
            }
        }

        public static void Info(string message)
        {
            Write("INFO", message, null);
        }

        public static void Error(string message, Exception exception = null)
        {
            Write("ERROR", message, exception);
        }

        private static void Write(string level, string message, Exception exception)
        {
            try
            {
                lock (Sync)
                {
                    string path = LogPath;
                    Directory.CreateDirectory(Path.GetDirectoryName(path));

                    var info = new FileInfo(path);
                    if (info.Exists && info.Length > 1024 * 1024)
                        File.Delete(path);

                    var sb = new StringBuilder();
                    sb.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"));
                    sb.Append(" [").Append(level).Append("] ").Append(message);
                    if (exception != null)
                    {
                        sb.AppendLine();
                        sb.Append(exception);
                    }
                    sb.AppendLine();

                    File.AppendAllText(path, sb.ToString(), new UTF8Encoding(false));
                }
            }
            catch
            {
                // Logging must never crash the application.
            }
        }
    }
}
