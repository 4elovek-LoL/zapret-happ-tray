using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;

namespace ZapretHappTray
{
    internal sealed class AppPolicy
    {
        private AppRule current, candidate;
        private int samples;
        private string baseline;
        public string Target = "";
        public bool Finishing;
        public AppRule Winner { get { return current; } }
        public bool Pending { get { return current!=candidate; } }

        public void Step(AppRule[] rules, AppSnapshot s, bool up)
        {
            var selected=rules.FirstOrDefault(r=>r.Applies(s));
            if(selected!=candidate) { candidate=selected; samples=0; }
            if(++samples<2 || selected==current) return;
            if(selected!=null)
            {
                if(current==null && !Finishing) baseline=up ? "vpn" : "direct";
                Target=selected.Mode;
                Finishing=false;
            }
            else
            {
                Target=current.After=="restore" ? baseline : current.After=="keep" ? "" : current.After;
                Finishing=Target!="";
            }
            current=selected;
        }

        public void Finish() { if(Finishing) { Finishing=false; Target=""; } }
    }

    // A separate on-demand task runs the VPN client at ordinary user integrity.
    // Its action is fixed, with no process names or user-supplied command lines.
    internal static class UserSwitch
    {
        public const string TaskName="ZapretHappTray-ApplyMode";
        public static void Request(bool validateOnly=false)
        {
            dynamic scheduler=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
            scheduler.Connect();
            dynamic root=scheduler.GetFolder("\\");
            string exe=Path.Combine(Application.StartupPath,"AppSwitch.exe");
            if(!validateOnly && !File.Exists(exe)) throw new FileNotFoundException("Не найден AppSwitch.exe.");
            dynamic old=null;
            try { old=root.GetTask(TaskName); } catch(COMException) {} catch(FileNotFoundException) {}
            if(old!=null && (int)old.State==4) return;
            dynamic def=scheduler.NewTask(0);
            string sid=WindowsIdentity.GetCurrent().User.Value;
            def.RegistrationInfo.Description="Zapret × VPN. Переключение по запросу приложения без повышения прав.";
            def.Principal.UserId=sid;
            def.Principal.LogonType=3;
            def.Principal.RunLevel=0;
            def.Settings.AllowDemandStart=true;
            def.Settings.DisallowStartIfOnBatteries=false;
            def.Settings.StopIfGoingOnBatteries=false;
            def.Settings.ExecutionTimeLimit="PT1M";
            def.Settings.MultipleInstances=2;
            dynamic action=def.Actions.Create(0);
            action.Path=exe;
            action.WorkingDirectory=Application.StartupPath;
            if(validateOnly)
            {
                root.RegisterTaskDefinition(null,def,1,sid,null,3);
                return;
            }
            dynamic task=root.RegisterTaskDefinition(TaskName,def,6,sid,null,3);
            task.Run(null);
        }
    }

    internal sealed class AppAutomation : IDisposable
    {
        private readonly EventWaitHandle vpn=new EventWaitHandle(false,EventResetMode.ManualReset,Rules.AppVpnEvent);
        private readonly EventWaitHandle direct=new EventWaitHandle(false,EventResetMode.ManualReset,Rules.AppDirectEvent);
        private AppPolicy policy=new AppPolicy();
        private Rules rules;
        private string published="", lastName="";
        private DateTime next, expires, settling;
        private int tries;
        internal volatile string Message="";
        private readonly Action switchClient;
        public AppAutomation() : this(delegate { UserSwitch.Request(); }) {}
        internal AppAutomation(Action request) { switchClient=request; }

        private void Publish(string mode)
        {
            if(mode==published) return;
            if(mode=="vpn") { direct.Reset(); vpn.Set(); }
            else if(mode=="direct") { vpn.Reset(); direct.Set(); }
            else { vpn.Reset(); direct.Reset(); }
            published=mode;
            tries=0;
            next=DateTime.MinValue;
            expires=DateTime.UtcNow.AddSeconds(45);
        }

        public void Reset()
        {
            if(rules==null) return;
            Publish(""); rules=null; Message=""; lastName="";
            policy=new AppPolicy(); settling=DateTime.MinValue;
        }

        public void Tick(Rules config, bool up)
        {
            if(config!=rules)
            {
                if(rules!=null && SameRules(rules,config)) config.Apps=rules.Apps;
                else if (rules!=null && policy.Winner!=null && config.Apps.Any(a=>a.Enabled && a.File==policy.Winner.File && a.When==policy.Winner.When))
                {
                    tries=0;
                    next=DateTime.MinValue;
                }
                else Reset();
                rules=config;
            }
            if(!config.Apps.Any(x=>x.Enabled)) return;
            DateTime now=DateTime.UtcNow;
            bool finishing=policy.Finishing;
            policy.Step(config.Apps,AppSnapshot.Capture(config.Apps),up);
            if (!finishing && policy.Finishing) expires=now.AddSeconds(45);
            if(policy.Pending) return;
            string mode=policy.Target;
            bool desired=mode=="vpn";
            if(policy.Finishing && ((up==desired && now>=settling) || now>=expires))
            {
                if(up!=desired) AppLog.Write("Не удалось вернуть режим. Проверьте VPN-клиент.");
                policy.Finish(); mode="";
            }
            Publish(mode);
            string name=policy.Winner==null ? "" : policy.Winner.Name;
            if(name!=lastName)
            {
                AppLog.Write(name=="" ? "Условие приложения перестало действовать." :
                    "Правило «"+name+"» → "+(desired ? "VPN" : "zapret"));
                lastName=name;
            }
            if(mode=="") { Message=""; return; }
            string action=desired ? "VPN" : "zapret";
            Message=(policy.Finishing ? "После завершения" : name)+"  →  "+action;
            if(up==desired) { tries=0; next=DateTime.MinValue; return; }
            if(config.Driver=="manual" || (!desired && config.Driver=="amnezia" &&
                Detector.Detect(config).IndexOf("amnezia",StringComparison.OrdinalIgnoreCase)<0))
            {
                Message+=desired ? "  ·  Подключите VPN вручную" : "  ·  Отключите VPN вручную";
                return;
            }
            if(tries>=2) { Message+="  ·  Проверьте клиент VPN"; return; }
            if(now<next) return;
            tries++;
            next=now.AddSeconds(18);
            settling=now.AddSeconds(10);
            try
            {
                switchClient();
                AppLog.Write(desired ? "Запрошено подключение VPN." : "Запрошено отключение VPN.");
            }
            catch(Exception ex) { AppLog.Write("Ошибка запуска переключения: "+ex.Message); }
        }

        static bool SameRules(Rules a,Rules b)
        {
            if(a.Apps.Length!=b.Apps.Length || a.Driver!=b.Driver) return false;
            for(int i=0;i<a.Apps.Length;i++)
            {
                var x=a.Apps[i]; var y=b.Apps[i];
                if(x.File!=y.File || x.Enabled!=y.Enabled || x.When!=y.When || x.Mode!=y.Mode || x.After!=y.After) return false;
            }
            return true;
        }

        public void Dispose() { Reset(); vpn.Dispose(); direct.Dispose(); }
    }
}
