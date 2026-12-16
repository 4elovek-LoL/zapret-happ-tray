using System;
using System.Diagnostics;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;

namespace ZapretHappTray
{
    internal static class Program
    {
        private const string MutexName = @"Local\ZapretHappTray_Mutex";
        private const string ShowEventName = @"Local\ZapretHappTray_Show";

        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool startMinimized = false;
            bool preview = false;
            foreach (string arg in args)
            {
                if (string.Equals(arg, "--minimized", StringComparison.OrdinalIgnoreCase))
                {
                    startMinimized = true;
                }
                else if (string.Equals(arg, "--preview", StringComparison.OrdinalIgnoreCase))
                {
                    preview = true;
                }
            }

            bool createdNew;
            Mutex mutex = new Mutex(true, MutexName, out createdNew);
            if (!createdNew)
            {
                if (!startMinimized)
                {
                    SignalExistingToShow();
                }
                return;
            }

            if (!preview && !IsAdministrator())
            {
                try
                {
                    mutex.ReleaseMutex();
                }
                catch
                {
                }
                mutex.Dispose();
                RelaunchElevated(args);
                return;
            }

            EventWaitHandle showEvent = null;
            try
            {
                showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
                SetupExceptionHandling();
                if (!preview)
                {
                    StartupTask.RemoveLegacyTaskAndWatcher();
                }

                using (MainForm form = new MainForm(startMinimized, showEvent, preview))
                {
                    Application.Run(form);
                }
            }
            catch (Exception ex)
            {
                try
                {
                    AppLog.Write("Критическая ошибка: " + ex);
                }
                catch
                {
                }
                MessageBox.Show(
                    "Не удалось запустить приложение:\n" + ex.Message,
                    "Zapret × Happ",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            finally
            {
                if (showEvent != null)
                {
                    showEvent.Dispose();
                }
                try
                {
                    mutex.ReleaseMutex();
                }
                catch
                {
                }
                mutex.Dispose();
            }
        }

        private static bool IsAdministrator()
        {
            try
            {
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                {
                    WindowsPrincipal principal = new WindowsPrincipal(identity);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        private static void RelaunchElevated(string[] args)
        {
            try
            {
                ProcessStartInfo startInfo = new ProcessStartInfo(Application.ExecutablePath);
                startInfo.UseShellExecute = true;
                startInfo.Verb = "runas";
                if (args != null && args.Length > 0)
                {
                    startInfo.Arguments = string.Join(" ", args);
                }
                Process.Start(startInfo);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Для управления службой zapret нужны права администратора.\n" + ex.Message,
                    "Zapret × Happ",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
        }

        private static void SignalExistingToShow()
        {
            try
            {
                bool createdNew;
                using (EventWaitHandle showEvent = new EventWaitHandle(
                    false,
                    EventResetMode.AutoReset,
                    ShowEventName,
                    out createdNew))
                {
                    if (!createdNew)
                    {
                        showEvent.Set();
                    }
                }
            }
            catch
            {
            }
        }

        private static void SetupExceptionHandling()
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
            {
                try
                {
                    AppLog.Write("Исключение интерфейса: " + e.Exception);
                }
                catch
                {
                }
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
            {
                try
                {
                    AppLog.Write("Необработанное исключение: " + e.ExceptionObject);
                }
                catch
                {
                }
            };
        }
    }
}
