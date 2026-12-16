using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Security;
using System.Security.Principal;
using System.Text;
using System.Windows.Forms;

namespace ZapretHappTray
{
    internal static class StartupTask
    {
        public const string TaskName = "ZapretHappTray";
        public const int TaskSchemaVersion = 2;
        private const string LegacyTaskName = "Zapret-Happ-AutoSwitch";

        public static bool IsInstalled()
        {
            string output;
            return RunSchtasks(string.Format("/Query /TN \"{0}\"", TaskName), out output) == 0;
        }

        public static bool Enable(out string error)
        {
            error = null;
            string tempFile = null;
            try
            {
                string exe = Application.ExecutablePath;
                string exeDirectory = Path.GetDirectoryName(exe) ?? string.Empty;
                string userSid;
                string userName;
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                {
                    userSid = identity.User != null ? identity.User.Value : string.Empty;
                    userName = identity.Name;
                }
                if (string.IsNullOrEmpty(userSid))
                {
                    error = "Cannot determine current user SID.";
                    AppLog.Write(error);
                    return false;
                }

                string xml = string.Format(
                    CultureInfo.InvariantCulture,
                    "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                    "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                    "  <RegistrationInfo>\r\n" +
                    "    <Author>{0}</Author>\r\n" +
                    "    <Description>Automatic zapret service switching for Happ VPN.</Description>\r\n" +
                    "  </RegistrationInfo>\r\n" +
                    "  <Triggers>\r\n" +
                    "    <LogonTrigger>\r\n" +
                    "      <Enabled>true</Enabled>\r\n" +
                    "      <UserId>{1}</UserId>\r\n" +
                    "      <Delay>PT3S</Delay>\r\n" +
                    "    </LogonTrigger>\r\n" +
                    "  </Triggers>\r\n" +
                    "  <Principals>\r\n" +
                    "    <Principal id=\"Author\">\r\n" +
                    "      <UserId>{1}</UserId>\r\n" +
                    "      <LogonType>InteractiveToken</LogonType>\r\n" +
                    "      <RunLevel>HighestAvailable</RunLevel>\r\n" +
                    "    </Principal>\r\n" +
                    "  </Principals>\r\n" +
                    "  <Settings>\r\n" +
                    "    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n" +
                    "    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n" +
                    "    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n" +
                    "    <AllowHardTerminate>true</AllowHardTerminate>\r\n" +
                    "    <StartWhenAvailable>true</StartWhenAvailable>\r\n" +
                    "    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>\r\n" +
                    "    <IdleSettings>\r\n" +
                    "      <StopOnIdleEnd>true</StopOnIdleEnd>\r\n" +
                    "      <RestartOnIdle>false</RestartOnIdle>\r\n" +
                    "    </IdleSettings>\r\n" +
                    "    <AllowStartOnDemand>true</AllowStartOnDemand>\r\n" +
                    "    <Enabled>true</Enabled>\r\n" +
                    "    <Hidden>false</Hidden>\r\n" +
                    "    <RunOnlyIfIdle>false</RunOnlyIfIdle>\r\n" +
                    "    <WakeToRun>false</WakeToRun>\r\n" +
                    "    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>\r\n" +
                    "    <Priority>7</Priority>\r\n" +
                    "  </Settings>\r\n" +
                    "  <Actions Context=\"Author\">\r\n" +
                    "    <Exec>\r\n" +
                    "      <Command>{2}</Command>\r\n" +
                    "      <Arguments>--minimized</Arguments>\r\n" +
                    "      <WorkingDirectory>{3}</WorkingDirectory>\r\n" +
                    "    </Exec>\r\n" +
                    "  </Actions>\r\n" +
                    "</Task>\r\n",
                    SecurityElement.Escape(userName ?? string.Empty),
                    SecurityElement.Escape(userSid),
                    SecurityElement.Escape("\"" + exe + "\""),
                    SecurityElement.Escape(exeDirectory));

                tempFile = Path.Combine(
                    Path.GetTempPath(),
                    "ZapretHappTrayTask-" + Guid.NewGuid().ToString("N") + ".xml");
                File.WriteAllText(tempFile, xml, Encoding.Unicode);

                string output;
                string args = string.Format(
                    "/Create /TN \"{0}\" /XML \"{1}\" /F",
                    TaskName,
                    tempFile);
                int code = RunSchtasks(args, out output);

                if (code != 0)
                {
                    error = "schtasks /Create /XML failed (" + code + "): " + (output ?? string.Empty).Trim();
                    AppLog.Write(error);
                    return false;
                }
                if (!IsInstalled())
                {
                    error = "Task was created but could not be queried.";
                    AppLog.Write(error);
                    return false;
                }
                AppLog.Write("Автозапуск включён: задача '" + TaskName + "' создана.");
                return true;
            }
            catch (Exception ex)
            {
                error = "Task registration failed: " + ex.Message;
                AppLog.Write(error);
                return false;
            }
            finally
            {
                try
                {
                    if (tempFile != null && File.Exists(tempFile))
                    {
                        File.Delete(tempFile);
                    }
                }
                catch
                {
                }
            }
        }

        public static bool Disable(out string error)
        {
            error = null;
            string output;
            int code = RunSchtasks(string.Format("/Delete /TN \"{0}\" /F", TaskName), out output);
            if (code != 0 && IsInstalled())
            {
                error = "schtasks /Delete failed (" + code + "): " + (output ?? string.Empty).Trim();
                AppLog.Write(error);
                return false;
            }
            AppLog.Write("Автозапуск выключен: задача '" + TaskName + "' удалена.");
            return true;
        }

        public static void RemoveLegacyTaskAndWatcher()
        {
            string output;
            int code = RunSchtasks(string.Format("/Delete /TN \"{0}\" /F", LegacyTaskName), out output);
            if (code == 0)
            {
                AppLog.Write("Удалена старая задача фонового наблюдателя '" + LegacyTaskName + "'.");
            }

            try
            {
                string query = "SELECT ProcessId, CommandLine FROM Win32_Process WHERE Name='powershell.exe' OR Name='pwsh.exe'";
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(query))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        try
                        {
                            string commandLine = Convert.ToString(obj["CommandLine"]);
                            if (string.IsNullOrEmpty(commandLine) ||
                                commandLine.IndexOf("happ-vpn-autoswitch.ps1", StringComparison.OrdinalIgnoreCase) < 0)
                            {
                                continue;
                            }
                            uint pidValue = Convert.ToUInt32(obj["ProcessId"]);
                            if (pidValue == 0)
                            {
                                continue;
                            }
                            using (Process process = Process.GetProcessById((int)pidValue))
                            {
                                process.Kill();
                                AppLog.Write("Остановлен старый фоновый наблюдатель (PID " + pidValue + ").");
                            }
                        }
                        catch
                        {
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                AppLog.Write("Очистка старого наблюдателя: " + ex.Message);
            }
        }

        private static int RunSchtasks(string arguments, out string output)
        {
            output = string.Empty;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("schtasks.exe", arguments);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (Process process = Process.Start(psi))
                {
                    string stdout = process.StandardOutput.ReadToEnd();
                    string stderr = process.StandardError.ReadToEnd();
                    process.WaitForExit();
                    output = stdout + stderr;
                    return process.ExitCode;
                }
            }
            catch (Exception ex)
            {
                output = ex.Message;
                return -1;
            }
        }
    }
}
