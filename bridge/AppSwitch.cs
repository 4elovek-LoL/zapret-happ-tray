using System;

namespace ZapretHappTray
{
    internal static class AppSwitch
    {
        [MTAThread]
        public static int Main()
        {
            try
            {
                var rules=Rules.Load();
                string mode=Rules.AppMode();
                if(!Bridge.Enabled() || mode=="") return 0;
                string adapter=Detector.Detect(rules);
                bool connect=mode=="vpn";
                if((adapter.Length>0)==connect) return 0;
                string error=Bridge.Switch(rules,connect,adapter,true);
                if(error=="") return 0;
                AppLog.Write("Не удалось изменить VPN. "+error);
            }
            catch(Exception ex) { AppLog.Write("Ошибка переключения VPN. "+ex.Message); }
            return 1;
        }
    }
}
