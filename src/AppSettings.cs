using System;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace ZapretHappTray
{
    internal sealed class AppSettings
    {
        public bool AutoMode = true;
        public bool StartWithWindows = true;
        public int TaskVersion = 0;

        public static AppSettings Load()
        {
            AppSettings result = new AppSettings();
            try
            {
                if (File.Exists(AppPaths.SettingsPath))
                {
                    foreach (string raw in File.ReadAllLines(AppPaths.SettingsPath, Encoding.UTF8))
                    {
                        string line = raw.Trim();
                        if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";"))
                        {
                            continue;
                        }
                        int eq = line.IndexOf('=');
                        if (eq < 0)
                        {
                            continue;
                        }
                        string key = line.Substring(0, eq).Trim();
                        string value = line.Substring(eq + 1).Trim();
                        if (string.Equals(key, "TaskVersion", StringComparison.OrdinalIgnoreCase))
                        {
                            int version;
                            if (int.TryParse(value, out version))
                            {
                                result.TaskVersion = version;
                            }
                            continue;
                        }
                        bool parsed;
                        if (!bool.TryParse(value, out parsed))
                        {
                            continue;
                        }
                        if (string.Equals(key, "AutoMode", StringComparison.OrdinalIgnoreCase))
                        {
                            result.AutoMode = parsed;
                        }
                        else if (string.Equals(key, "StartWithWindows", StringComparison.OrdinalIgnoreCase))
                        {
                            result.StartWithWindows = parsed;
                        }
                    }
                }
            }
            catch
            {
            }
            return result;
        }

        public void Save()
        {
            try
            {
                File.WriteAllLines(
                    AppPaths.SettingsPath,
                    new string[]
                    {
                        "# Zapret x Happ settings",
                        "AutoMode=" + (AutoMode ? "true" : "false"),
                        "StartWithWindows=" + (StartWithWindows ? "true" : "false"),
                        "TaskVersion=" + TaskVersion
                    },
                    Encoding.UTF8);
            }
            catch
            {
            }
        }
    }
}
