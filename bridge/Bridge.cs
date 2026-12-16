using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Automation;
using System.Runtime.InteropServices;

namespace ZapretHappTray
{
    // Runs under the browser account. Never accepts paths, URLs or command arguments from a tab.
    internal static class Bridge
    {
        private const string Origin="chrome-extension://jihpmjfcgffcodakndjigcmhajehippc/";
        private static readonly StableState stable=new StableState();
        private static readonly JavaScriptSerializer json=new JavaScriptSerializer();
        private static DateTime next=DateTime.MinValue;
        private static string lastRequest="";
        private static DateTime sample=DateTime.MinValue;
        private static string last="";
        public class Request { public string action { get;set; } public bool confirmed { get;set; } }

        internal static bool Enabled()
        {
            try
            {
                using(var handle=EventWaitHandle.OpenExisting(Rules.AutoEvent,EventWaitHandleRights.Synchronize))
                    return handle.WaitOne(0);
            }
            catch(WaitHandleCannotBeOpenedException) { return false; }
        }

        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd,int cmd);

        internal static AutomationElement FindButton(IntPtr hwnd,bool connect)
        {
            var root=AutomationElement.FromHandle(hwnd);
            var buttons=root.FindAll(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button));
            foreach(AutomationElement b in buttons)
            {
                string label=b.Current.Name.Trim();
                if (b.Current.AutomationId.Contains(".ConnectButton_") && b.Current.IsEnabled &&
                    (connect ? label=="Подключиться" || label=="Connect" : label=="Подключено" || label=="Connected"))
                    return b;
            }
            return null;
        }

        private static Process Client()
        {
            return Process.GetProcessesByName("AmneziaVPN").FirstOrDefault(p=>
                p.SessionId==Process.GetCurrentProcess().SessionId &&
                string.Equals(p.MainModule.FileName,Rules.AmneziaPath,StringComparison.OrdinalIgnoreCase));
        }

        private static void Amnezia(bool connect,bool app)
        {
            var proc=Client();
            if(proc==null || proc.MainWindowHandle==IntPtr.Zero)
                Launch(Rules.AmneziaPath,"");
            for(int i=0;i<32;i++)
            {
                proc=Client();
                if(proc!=null && proc.MainWindowHandle!=IntPtr.Zero)
                {
                    var hwnd=proc.MainWindowHandle;
                    if (i==12 && IsIconic(hwnd)) ShowWindowAsync(hwnd,9);
                    var button=FindButton(hwnd,connect);
                    if(button!=null)
                    {
                        object pattern;
                        if(!button.TryGetCurrentPattern(InvokePattern.Pattern,out pattern))
                            throw new InvalidOperationException("Кнопка Amnezia не поддерживает автоматизацию. Переключите VPN вручную.");
                        if (Allowed(connect,app)) ((InvokePattern)pattern).Invoke();
                        return;
                    }
                }
                Thread.Sleep(220);
            }
            throw new InvalidOperationException("Откройте главный экран Amnezia и переключите VPN вручную или повторите попытку.");
        }

        private static void Launch(string exe,string args)
        {
            var start=new ProcessStartInfo(exe,args) {UseShellExecute=false,CreateNoWindow=true,
                WorkingDirectory=Path.GetDirectoryName(exe),RedirectStandardInput=true,
                RedirectStandardOutput=true,RedirectStandardError=true};
            var p=Process.Start(start);
            p.StandardInput.Close();
            p.BeginOutputReadLine(); p.BeginErrorReadLine();
        }

        private static bool Allowed(bool connect,bool app)
        {
            string held=Rules.AppMode();
            return Enabled() && (app ? held==(connect ? "vpn" : "direct") : held=="");
        }

        internal static string Switch(Rules r,bool connect,string adapter,bool app=false)
        {
            if(!Allowed(connect,app)) return "Режим изменился.";
            if (new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
                return "Откройте браузер без прав администратора.";
            r.Validate();
            if (r.Driver=="amnezia")
            {
                if (!connect && adapter.IndexOf("amnezia",StringComparison.OrdinalIgnoreCase)<0)
                    return "Подключён другой VPN. Отключите его вручную.";
                Amnezia(connect,app);
            }
            else if (r.Driver=="ras")
                Launch(Path.Combine(Environment.SystemDirectory,"rasdial.exe"),"\""+r.Profile+"\""+(connect ? "" : " /disconnect"));
            else if (r.Driver=="cli") Launch(r.ProgramPath,connect ? r.OnArgs : r.OffArgs);
            else return connect ? "Подключите VPN вручную." : "Отключите VPN вручную.";
            return "";
        }

        internal static object Reply(Request req)
        {
            Rules r=Rules.Load();
            bool enabled=Enabled();
            string adapter=Detector.Detect(r);
            if((DateTime.UtcNow-sample).TotalMilliseconds>=350 || adapter!=last)
            {
                stable.Update(adapter); sample=DateTime.UtcNow; last=adapter;
            }
            string service="Unknown", error="";
            try { using (var ctl=new ServiceController("zapret")) service=ctl.Status.ToString(); }
            catch { error="Служба zapret недоступна."; }
            bool up=adapter.Length>0;
            string ready=!stable.Ready ? "" : up && service=="Stopped" ? "vpn" : !up && service=="Running" ? "direct" : "";
            bool connect=req.action=="vpn";
            if (!enabled) error="Запустите Zapret × VPN и включите автопереключение.";
            string held=enabled ? Rules.AppMode() : "";
            if(held!="" && held!=(up ? "vpn" : "direct")) ready="";
            bool target=connect ? r.Vpn.Length>0 : req.action=="direct" && r.Direct.Length>0 && (!r.AskDisconnect || req.confirmed);
            if(target && held=="" && enabled && stable.Ready && error=="" && up!=connect)
            {
                if(req.action==lastRequest && DateTime.UtcNow<next) error="Предыдущая команда ещё выполняется. При необходимости повторите попытку.";
                else
                {
                    lastRequest=req.action;
                    next=DateTime.UtcNow.AddSeconds(8);
                    try { error=Switch(r,connect,adapter); }
                    catch(Exception ex) { error=ex.Message; }
                }
            }
            return new {held,vpn=r.Vpn,direct=r.Direct,ask=r.AskDisconnect,enabled,stable=stable.Ready,up,ready,error,driver=r.Driver};
        }

        [MTAThread]
        public static void Main(string[] args)
        {
            if(args.Length<1 || args[0]!=Origin) return;
            using(var input=new BinaryReader(Console.OpenStandardInput()))
            using(var output=new BinaryWriter(Console.OpenStandardOutput()))
            try
            {
                while(true)
                {
                    int length=input.ReadInt32();
                    if(length<1 || length>2048) return;
                    var bytes=input.ReadBytes(length);
                    if(bytes.Length!=length) return;
                    object reply;
                    try { reply=Reply(json.Deserialize<Request>(Encoding.UTF8.GetString(bytes))); }
                    catch(Exception ex) { reply=new {failure=ex.Message}; }
                    byte[] answer=Encoding.UTF8.GetBytes(json.Serialize(reply));
                    output.Write(answer.Length); output.Write(answer); output.Flush();
                }
            }
            catch(IOException) {}
        }
    }
}
