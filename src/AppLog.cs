using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace ZapretHappTray
{
    internal static class AppPaths
    {
        public static readonly string DataDirectory;
        public static readonly string LogPath;
        public static readonly string SettingsPath;

        static AppPaths()
        {
            string baseDirectory = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(baseDirectory))
            {
                baseDirectory = Path.GetTempPath();
            }
            DataDirectory = Path.Combine(baseDirectory, "ZapretHappTray");
            try
            {
                Directory.CreateDirectory(DataDirectory);
            }
            catch
            {
            }
            LogPath = Path.Combine(DataDirectory, "ZapretHappTray.log");
            SettingsPath = Path.Combine(DataDirectory, "settings.ini");
        }
    }

    internal static class AppLog
    {
        private static readonly object Sync = new object();
        private static readonly List<string> Recent = new List<string>();
        private const int MaxRecent = 400;
        private static readonly string _logPath;
        private static int _version;

        static AppLog()
        {
            _logPath = AppPaths.LogPath;
        }

        public static bool Preview;

        public static string FilePath
        {
            get { return _logPath; }
        }

        public static int Version
        {
            get
            {
                lock (Sync)
                {
                    return _version;
                }
            }
        }

        public static string[] GetRecent()
        {
            lock (Sync)
            {
                return Recent.ToArray();
            }
        }

        public static void Write(string message)
        {
            string line = string.Format(
                CultureInfo.InvariantCulture,
                "[{0}] {1}",
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                message);

            lock (Sync)
            {
                Recent.Add(line);
                if (Recent.Count > MaxRecent)
                {
                    Recent.RemoveAt(0);
                }
                _version++;

                if (Preview) return;
                try
                {
                    if (File.Exists(_logPath) && (new FileInfo(_logPath).Length > 1024 * 1024))
                    {
                        string old = _logPath + ".old";
                        if (File.Exists(old))
                        {
                            File.Delete(old);
                        }
                        File.Move(_logPath, old);
                    }
                    File.AppendAllText(_logPath, line + Environment.NewLine, Encoding.UTF8);
                }
                catch
                {
                    // Logging must never break the application.
                }
            }
        }

        public static void Write(string format, params object[] args)
        {
            Write(string.Format(CultureInfo.InvariantCulture, format, args));
        }
    }
}
