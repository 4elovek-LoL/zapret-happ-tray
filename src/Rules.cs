using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Security.AccessControl;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace ZapretHappTray
{
    public sealed class AppRule
    {
        public string File = "";
        public string When = "running";
        public string Mode = "vpn";
        public string After = "restore";
        public bool Enabled = true;
        internal AppRule Copy() { return (AppRule)MemberwiseClone(); }
        internal bool Applies(AppSnapshot s)
        {
            return Enabled && s.Running.Contains(File) && (When=="running" ||
                (When=="active" && s.IsActive(File)) || (When=="background" && !s.IsActive(File)));
        }
        internal string Name { get { return Path.GetFileName(File); } }
    }

    internal sealed class AppSnapshot
    {
        public readonly HashSet<string> Running = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> Visible = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public string Active = "";
        public bool IsActive(string path) { return string.Equals(path,Active,StringComparison.OrdinalIgnoreCase); }

        delegate bool WindowCallback(IntPtr hwnd,IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumWindows(WindowCallback callback,IntPtr data);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr hwnd);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr handle,out int pid);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int access,bool inherit,int id);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
        static extern bool QueryFullProcessImageName(IntPtr process,uint flags,StringBuilder image,ref int length);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
        static readonly int session = Process.GetCurrentProcess().SessionId;

        static string ImagePath(int id)
        {
            IntPtr handle=OpenProcess(0x1000,false,id); // PROCESS_QUERY_LIMITED_INFORMATION
            if(handle==IntPtr.Zero) return null;
            try
            {
                int length=2048;
                var path=new StringBuilder(length);
                return QueryFullProcessImageName(handle,0,path,ref length) ? path.ToString() : null;
            }
            finally { CloseHandle(handle); }
        }

        public static AppSnapshot Capture(IEnumerable<AppRule> filter)
        {
            var result=new AppSnapshot();
            int focus;
            GetWindowThreadProcessId(GetForegroundWindow(),out focus);
            var names=filter==null ? null : new HashSet<string>(filter.Where(x=>x.Enabled)
                .Select(x=>Path.GetFileNameWithoutExtension(x.File)),StringComparer.OrdinalIgnoreCase);
            if(names!=null && names.Count==0) return result;
            var shown=new HashSet<int>();
            if(filter==null) EnumWindows(delegate(IntPtr hwnd, IntPtr data) {
                if(IsWindowVisible(hwnd) && !IsIconic(hwnd) && GetWindowTextLength(hwnd)>0)
                {
                    int pid;
                    GetWindowThreadProcessId(hwnd,out pid);
                    shown.Add(pid);
                }
                return true;
            },IntPtr.Zero);
            foreach(var proc in Process.GetProcesses())
            using(proc)
            {
                try
                {
                    if ((names!=null && !names.Contains(proc.ProcessName)) || proc.SessionId!=session) continue;
                    string file=ImagePath(proc.Id);
                    if(string.IsNullOrEmpty(file) || !file.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)) continue;
                    if (proc.Id==focus) result.Active=file;
                    result.Running.Add(file);
                    if(shown.Contains(proc.Id)) result.Visible.Add(file);
                }
                catch(InvalidOperationException) {}
                catch(System.ComponentModel.Win32Exception) {}
            }
            return result;
        }
    }

    public sealed class Rules
    {
        public AppRule[] Apps = new AppRule[0];
#if TESTS
        public static readonly string AppVpnEvent = @"Local\ZapretTrayTestVPN"+Process.GetCurrentProcess().Id;
        public static readonly string AppDirectEvent = @"Local\ZapretTrayTestDirect"+Process.GetCurrentProcess().Id;
#else
        public const string AppVpnEvent = @"Local\ZapretHappTray_AppVPN21";
        public const string AppDirectEvent = @"Local\ZapretHappTray_AppDirect21";
#endif
        public static string AppMode()
        {
            if (Signaled(AppVpnEvent)) return "vpn";
            if (Signaled(AppDirectEvent)) return "direct";
            return "";
        }
        private static bool Signaled(string name)
        {
            try
            {
                using(var ev=EventWaitHandle.OpenExisting(name,EventWaitHandleRights.Synchronize)) return ev.WaitOne(0);
            }
            catch(WaitHandleCannotBeOpenedException) { return false; }
        }
        public const string AutoEvent = @"Local\ZapretHappTray_AutoV2";
        public static readonly string FileName = Path.Combine(AppPaths.DataDirectory, "rules.json");
        public string[] Vpn = new string[0], Direct = new string[0];
        public string[] Include = new string[0], Ignore = new string[0];
        public bool SystemProxy, SyncList;
        public bool AskDisconnect = true;
        public string Driver = File.Exists(AmneziaPath) ? "amnezia" : "manual";
        public string Profile = "", ProgramPath = "", OnArgs = "", OffArgs = "";
        public static string AmneziaPath { get { return Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.ProgramFiles), @"AmneziaVPN\AmneziaVPN.exe"); } }

        public static Rules Load()
        {
            if (!File.Exists(FileName)) return new Rules();
            return new JavaScriptSerializer().Deserialize<Rules>(File.ReadAllText(FileName));
        }

        public void Save()
        {
            AtomicWrite(FileName, new JavaScriptSerializer().Serialize(this), null);
        }

        public static void AtomicWrite(string path, string body, string backup)
        {
            string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(tmp, body, new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(tmp, path, backup);
                else File.Move(tmp, path);
            }
            finally { if (File.Exists(tmp)) File.Delete(tmp); }
        }

        public static string Domain(string raw)
        {
            string s = raw.Trim().TrimEnd('.');
            if (s.StartsWith("*.")) s = s.Substring(2);
            Uri uri;
            if (!Uri.TryCreate(s.Contains("://") ? s : "https://" + s, UriKind.Absolute, out uri)
                || (uri.Scheme != "https" && uri.Scheme != "http") || uri.UserInfo.Length != 0
                || uri.HostNameType != UriHostNameType.Dns)
                throw new FormatException("Проверьте адрес «" + raw + "».");
            string host = new IdnMapping { UseStd3AsciiRules = true }.GetAscii(uri.Host.TrimEnd('.')).ToLowerInvariant();
            if (!host.Contains(".") || host.Length > 253 || host.Contains("*"))
                throw new FormatException("Нужен домен вида example.org.");
            return host;
        }

        public static string[] Domains(string value)
        {
            return Regex.Split(value.Trim(), @"[\s,;]+").Where(v => v.Length > 0).Select(Domain).Distinct().ToArray();
        }

        public static bool Matches(string host, string site)
        {
            return host == site || host.EndsWith("." + site, StringComparison.Ordinal);
        }

        public void Validate()
        {
            foreach(var a in Apps)
            {
                if(string.IsNullOrWhiteSpace(a.File) || !Path.IsPathRooted(a.File) || !a.File.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) ||
                    !new[]{"running","active","background"}.Contains(a.When) || !new[]{"vpn","direct"}.Contains(a.Mode) ||
                    !new[]{"restore","keep","vpn","direct"}.Contains(a.After))
                    throw new FormatException("Проверьте условия и путь к приложению.");
            }
            if(Apps.GroupBy(a=>a.File+"|"+a.When,StringComparer.OrdinalIgnoreCase).Any(g=>g.Count()>1))
                throw new FormatException("У этого приложения уже есть правило с таким условием.");
            if (Vpn.Any(v => Direct.Any(d => Matches(v,d) || Matches(d,v))))
                throw new FormatException("Один домен или его поддомен указан в двух списках. Выберите один режим.");
            if (Ignore.Intersect(Include, StringComparer.OrdinalIgnoreCase).Any())
                throw new FormatException("Один адаптер указан и в исключениях, и в списке VPN.");
            if (Driver == "ras" && (Profile.Length == 0 || Profile.Contains("\"") || Profile.StartsWith("/")))
                throw new FormatException("Укажите имя сохранённого подключения Windows.");
            if (Driver == "cli" && (!Path.IsPathRooted(ProgramPath) || !ProgramPath.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)
                || !File.Exists(ProgramPath) || ProgramPath.StartsWith(@"\\") || OnArgs == OffArgs))
                throw new FormatException("Укажите локальный EXE и разные аргументы подключения и отключения.");
        }
    }

    internal static class Detector
    {
        private static readonly Regex Known = new Regex(
            @"happ(?:[-_ ]|$)|amnezia|wireguard|wintun|openvpn|tap-windows|ovpn-dco|protonvpn|nordlynx|nordvpn|cloudflare warp|outline-tap|sing-box|hiddify|nekoray|v2ray|xray|clash|mihomo|fortinet|forticlient|anyconnect|cisco secure client|globalprotect|mullvad|windscribe|surfshark|expressvpn|adguardvpn|vpn|(?:^|[\s_-])(?:tun|tap|wg)\d*(?:$|[\s_-])",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex Excluded = new Regex(
            @"radmin|famatech|virtualbox|vmware|hyper-v|teredo|isatap|6to4|bluetooth|hamachi|zerotier|tailscale|wan miniport \(pppoe\)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static bool IsVpn(string name, string description, NetworkInterfaceType type, Rules rules)
        {
            if (type == NetworkInterfaceType.Loopback || rules.Ignore.Contains(name, StringComparer.OrdinalIgnoreCase)) return false;
            if (rules.Include.Contains(name, StringComparer.OrdinalIgnoreCase)) return true;
            string value = name + " " + description;
            return !Excluded.IsMatch(value) && (type == NetworkInterfaceType.Ppp ||
                type == NetworkInterfaceType.Tunnel || Known.IsMatch(value));
        }

        public static bool HasAddress(NetworkInterface nic)
        {
            return nic.GetIPProperties().UnicastAddresses.Any(x =>
                !IPAddress.IsLoopback(x.Address) && !x.Address.IsIPv6LinkLocal &&
                !x.Address.ToString().StartsWith("169.254.",StringComparison.Ordinal)
                && x.DuplicateAddressDetectionState != DuplicateAddressDetectionState.Duplicate);
        }

        public static string Detect(Rules rules)
        {
            var active = NetworkInterface.GetAllNetworkInterfaces().Where(n =>
                n.OperationalStatus == OperationalStatus.Up && IsVpn(n.Name, n.Description, n.NetworkInterfaceType, rules)
                && HasAddress(n)).Select(n => n.Name).OrderBy(x => x).ToList();
            if (rules.SystemProxy)
            {
                using (var proxy = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings"))
                    if (proxy != null && Convert.ToInt32(proxy.GetValue("ProxyEnable",0)) == 1 &&
                        !string.IsNullOrWhiteSpace(proxy.GetValue("ProxyServer") as string))
                        active.Add("Системный прокси");
            }
            return string.Join(", ", active);
        }
    }

    internal sealed class StableState
    {
        private string candidate;
        private int hits;
        public string Current { get; private set; }
        public bool Ready { get { return Current != null && Current == candidate; } }
        public bool Update(string value)
        {
            if (value != candidate) { candidate = value; hits = 0; }
            if (++hits < (value.Length == 0 ? 4 : 2) || value == Current) return false;
            Current = value;
            return true;
        }
    }
}
