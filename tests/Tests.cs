using System;
using System.Drawing;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Forms;

namespace ZapretHappTray
{
    internal static class Tests
    {
        private static int count;
        static void Check(bool value,string test)
        {
            if (!value) throw new Exception(test);
            Console.WriteLine("PASS " + test); count++;
        }
        static void Reject(Action test,string message)
        {
            try { test(); }
            catch(FormatException) { Check(true,message); return; }
            throw new Exception(message);
        }
        static void Render(Form form,string file)
        {
            using(var image=new Bitmap(form.Width,form.Height))
            {
                form.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));
                image.Save(file);
            }
        }
        [STAThread]
        public static void Main(string[] args)
        {
            Check(ZapretMonitor.Decide(true,true,true,"Running",0)==-1,"on -> stop");
            Check(ZapretMonitor.Decide(true,true,false,"Stopped",0)==1,"off -> start");
            Check(ZapretMonitor.Decide(true,true,true,"Stopped",0)==0,"already stopped");
            Check(ZapretMonitor.Decide(true,true,false,"Running",0)==0,"already started");
            Check(ZapretMonitor.Decide(true,false,false,"Stopped",0)==0,"transient");
            Check(ZapretMonitor.Decide(true,true,true,"StartPending",0)==0,"pending");
            Check(ZapretMonitor.Decide(false,true,true,"Running",0)==0,"pause");
            Check(ZapretMonitor.Decide(false,true,true,"Stopped",1)==1,"manual");
            var sampleA=new AppRule { File=@"C:\Example\Player.exe", Mode="vpn" };
            var sampleB=new AppRule { File=@"C:\Example\Browser.exe", Mode="direct",When="active",After="keep" };
            var rows=new[]{sampleB,sampleA};
            var snap=new AppSnapshot();
            var engine=new AppPolicy();
            snap.Running.Add(@"D:\Backup\Player.exe");
            Check(!sampleA.Applies(snap),"same file name, different path");
            snap.Running.Add(sampleA.File.ToUpperInvariant());
            Check(sampleA.Applies(snap),"running app in background");
            var bg=sampleA.Copy();bg.When="background";
            Check(bg.Applies(snap),"background condition");
            snap.Active=sampleA.File;
            Check(!bg.Applies(snap),"background not foreground");
            engine.Step(rows,snap,false);
            Check(engine.Target=="" && engine.Pending,"ignore transient process");
            engine.Step(rows,snap,false);
            Check(engine.Target=="vpn","app -> VPN");
            snap.Running.Add(sampleB.File);
            Check(!sampleB.Applies(snap),"inactive app");
            snap.Active=sampleB.File;
            engine.Step(rows,snap,true); engine.Step(rows,snap,true);
            Check(engine.Winner==sampleB && engine.Target=="direct","first matching rule");
            snap.Active="";
            engine.Step(rows,snap,false); engine.Step(rows,snap,false);
            Check(engine.Winner==sampleA && engine.Target=="vpn","fall back to second rule");
            snap.Running.Clear();
            engine.Step(rows,snap,true); engine.Step(rows,snap,true);
            Check(engine.Finishing && engine.Target=="direct","restore original state");
            engine.Finish();
            Check(!engine.Finishing && engine.Target=="","release after restore");
            foreach(var end in new[]{"vpn","direct","keep","restore"})
            {
                var a=sampleA.Copy(); a.After=end;
                var set=new[]{a};
                snap.Running.Add(a.File); engine.Step(set,snap,true); engine.Step(set,snap,true);
                snap.Running.Clear(); engine.Step(set,snap,false); engine.Step(set,snap,false);
                Check(engine.Target==(end=="keep"?"":end=="restore"?"vpn":end),"after "+end);
                engine.Finish();
            }
            var cur=new AppRule {File=Application.ExecutablePath};
            Check(cur.Applies(AppSnapshot.Capture(new[]{cur})),"real process by path");
            cur.Enabled=false;
            Check(!cur.Applies(AppSnapshot.Capture(null)),"disabled");
#if TESTS
            AppLog.Preview=true;
            int calls=0;
            var mock=new Rules { Driver="ras", Profile="Test", Apps=new[]{new AppRule { File=Application.ExecutablePath }} };
            using(var monitor=new AppAutomation(delegate { calls++; }))
            {
                monitor.Tick(mock,false); monitor.Tick(mock,false);
                Check(calls==1 && Rules.AppMode()=="vpn","observed process requests VPN");
                monitor.Tick(mock,false); monitor.Tick(mock,true);
                Check(calls==1 && monitor.Message.Contains("Tests.exe"),"no duplicate requests");
                mock.Apps[0].File=@"C:\Example\closed.exe";
                monitor.Tick(mock,true); monitor.Tick(mock,true);
                Check(calls==2 && Rules.AppMode()=="direct","on exit request zapret");
                monitor.Reset();
                Check(Rules.AppMode()=="","pause releases site lock");
            }
#endif
            var cfg=new Rules { Apps=rows };
            var codec=new System.Web.Script.Serialization.JavaScriptSerializer();
            Check(codec.Deserialize<Rules>(codec.Serialize(cfg)).Apps[0].When=="active","rules round trip");
            Check(codec.Deserialize<Rules>("{\"Vpn\":[\"example.com\"]}").Apps.Length==0,"upgrade from 2.0");
            Reject(delegate{new Rules{Apps=new[]{sampleA,sampleA.Copy()}}.Validate();},"duplicate condition");
            if(args.Contains("--probe"))
            {
                try { UserSwitch.Request(true); Console.WriteLine("PASS task definition validation"); }
                catch(Exception ex) { Console.WriteLine("Task validation: "+ex); }
            }
            Rules rules=new Rules();
            NetworkInterfaceType eth=NetworkInterfaceType.Ethernet;
            Check(Detector.IsVpn("happ-123","",eth,rules),"Happ");
            Check(Detector.IsVpn("AmneziaVPN","WireGuard Tunnel",eth,rules),"Amnezia");
            Check(Detector.IsVpn("client","TAP-Windows Adapter V9",eth,rules),"OpenVPN");
            Check(Detector.IsVpn("work","",NetworkInterfaceType.Ppp,rules),"RAS");
            Check(Detector.IsVpn("work","",NetworkInterfaceType.Tunnel,rules),"TUN");
            Check(!Detector.IsVpn("Radmin VPN","Famatech",eth,rules),"Radmin");
            Check(!Detector.IsVpn("Ethernet","Realtek PCIe",eth,rules),"Ethernet");
            Check(!Detector.IsVpn("vEthernet","Hyper-V Virtual Ethernet Adapter",eth,rules),"Hyper-V");
            Check(!Detector.IsVpn("Teredo Tunneling Pseudo-Interface","",NetworkInterfaceType.Tunnel,rules),"Teredo");
            rules.Include=new[]{"custom"}; rules.Ignore=new[]{"happ-123"};
            Check(Detector.IsVpn("Custom","",eth,rules),"explicit");
            Check(!Detector.IsVpn("HAPP-123","",eth,rules),"ignore");
            var s=new StableState();
            Check(!s.Update("a") && !s.Ready && s.Update("a") && s.Ready,"debounce up");
            Check(!s.Update("") && !s.Ready && !s.Update("a") && s.Ready,"flap");
            Check(!s.Update("b") && s.Update("b") && s.Current=="b","next tunnel");
            Check(!s.Update("") && !s.Update("") && !s.Update("") && s.Update("") && s.Ready && s.Current=="","debounce down");
            Check(Rules.Domains("EXAMPLE.com, https://example.com/x?i=1;\n*.Example.com").Single()=="example.com","domains");
            Check(Rules.Domain("пример.рф")=="xn--e1afmkfd.xn--p1ai","IDN");
            Check(!Rules.Matches("badexample.org","example.org"),"label boundary");
            Reject(delegate{ Rules.Domain("*.com"); },"reject wildcard TLD");
            Reject(delegate{ Rules.Domain("https://user:pwd@example.org"); },"reject credentials");
            rules.Vpn=new[]{"example.org"}; rules.Direct=new[]{"x.example.org"};
            Reject(rules.Validate,"conflict");
            var json=new System.Web.Script.Serialization.JavaScriptSerializer();
            var actual=json.Deserialize<Rules>(json.Serialize(rules));
            Check(actual.Vpn.Single()=="example.org" && actual.Include.Single()=="custom" && actual.Ignore.Single()=="happ-123","settings round trip");
            string old="# user\r\nexample.com\r\n";
            string first=HostList.Merge(old,rules.Vpn);
            string second=HostList.Merge(first,rules.Direct);
            Check(HostList.Merge(first,rules.Vpn)==first && HostList.Merge(second,new string[0])==old,"preserve user hostlist");
            Console.WriteLine("Detected VPN = "+Detector.Detect(new Rules()));
            Console.WriteLine("Found list = "+(HostList.Find()!=null));
            if(args.Contains("--render"))
            {
                Application.EnableVisualStyles();
                using(var evt=new EventWaitHandle(false, EventResetMode.AutoReset))
                using(var main=new MainForm(false,evt,true))
                {
                    main.StartPosition=FormStartPosition.Manual;
                    main.Location=new Point(-15000,-15000); main.ShowInTaskbar=false;
                    main.Opacity=0; main.Show(); Application.DoEvents();
                    Thread.Sleep(1600); Application.DoEvents();
                    Render(main,"main.png");
                    typeof(MainForm).GetMethod("ExitApplication",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(main,null);
                }
                using(var picker=new ProcessPicker())
                {
                    picker.StartPosition=FormStartPosition.Manual; picker.Location=new Point(-15000,-15000);
                    picker.Opacity=0; picker.Show(); Application.DoEvents();
                    var field=(TextBox)typeof(ProcessPicker).GetField("query",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(picker);
                    field.Text="AmneziaVPN.exe";
                    Render(picker,"picker.png");
                    var check=(CheckBox)typeof(ProcessPicker).GetField("background",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(picker);
                    var results=(AppList)typeof(ProcessPicker).GetField("list",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(picker);
                    field.Text="";
                    int all=results.Items.Count;
                    check.Checked=true;
                    Check(results.Items.Count<=all && all>0,"background filter");
                    field.Text="ExampleNameDoesNotExistForTest-5400";
                    Check(results.Items.Count==0,"process search");
                }
                using(var dialog=new RuleDialog(sampleA))
                {
                    dialog.StartPosition=FormStartPosition.Manual; dialog.Location=new Point(-15000,-15000);
                    dialog.Opacity=0; dialog.Show(); Application.DoEvents();
                    Render(dialog,"rule.png");
                }
                using(var form=new RulesForm(new Rules {Apps=new[]{sampleA,sampleB,new AppRule{File=@"C:\Example\Music.exe",When="background",After="direct"}}}))
                {
                    form.StartPosition=FormStartPosition.Manual;
                    form.Location=new Point(-15000,-15000); form.ShowInTaskbar=false;
                    form.Opacity=0; form.Show(); Application.DoEvents();
                    foreach(int i in new[]{0,1,2,3})
                    {
                        typeof(RulesForm).GetMethod("SelectPage",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(form,new object[]{i});
                        Render(form,"rules"+i+".png");
                        if(i==3)
                        {
                            var editor=(AppEditor)typeof(RulesForm).GetField("apps",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form);
                            var move=typeof(AppEditor).GetMethod("MoveBy",BindingFlags.Instance|BindingFlags.NonPublic);
                            move.Invoke(editor,new object[]{1});
                            Check(editor.Rules[0].File==sampleB.File,"priority down");
                            move.Invoke(editor,new object[]{-1});
                            Check(editor.Rules[0].File==sampleA.File,"priority up");
                        }
                    }
                }
            }
            if(args.Contains("--probe"))
            {
                var p=Process.GetProcessesByName("AmneziaVPN").FirstOrDefault();
                if(p!=null && p.MainWindowHandle!=IntPtr.Zero)
                {
                    var button=Bridge.FindButton(p.MainWindowHandle,false) ?? Bridge.FindButton(p.MainWindowHandle,true);
                    object pattern;
                    Console.WriteLine("Amnezia InvokePattern = "+(button!=null && button.TryGetCurrentPattern(InvokePattern.Pattern,out pattern)));
                }
            }
            Console.WriteLine("PASS total = "+count);
        }
    }
}
