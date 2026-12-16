using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Windows.Forms;

namespace ZapretHappTray
{
    internal sealed class RulesForm : Form
    {
        private readonly Rules original;
        public Rules Result;
        private TextBox vpn, direct, add, skip, profile, path, on, off;
        private CheckBox ask, sync, proxy;
        private SoftChoice driver;
        private readonly string[] modes = { "amnezia", "ras", "cli", "manual" };
        private Panel[] pages = new Panel[4];
        private AppEditor apps;
        private RoundedButton[] nav = new RoundedButton[4];

        private Label Note(Control c, string text, int x,int y,int width,int height, bool strong=false)
        {
            Label l = new Label { Text=text, Bounds=new Rectangle(x,y,width,height), ForeColor=strong ? Palette.Text : Palette.Muted,
                Font=new Font("Segoe UI",strong ? 10f : 9.25f,strong ? FontStyle.Bold : FontStyle.Regular),
                TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false };
            c.Controls.Add(l); return l;
        }
        private RoundedButton Btn(Control c,string text,int x,int y,int width,EventHandler action)
        {
            return Soft.Button(c,text,x,y,width,action);
        }
        private TextBox Field(Control c,string text,int x,int y,int width,int height=28)
        {
            var panel=Soft.Surface(c,x,y,width,height,Palette.Card);
            TextBox t=new TextBox { Multiline=height>30, Bounds=new Rectangle(10,height>30 ? 9:4,width-18,height>30 ? height-18:height-6),
                BackColor=Palette.Card, ForeColor=Palette.Text, BorderStyle=BorderStyle.None,
                ScrollBars=height>30 ? ScrollBars.Vertical : ScrollBars.None, Text=text, WordWrap=false };
            panel.Controls.Add(t); return t;
        }
        private CheckBox Check(Control c,string text,int y,bool value)
        {
            CheckBox b = new CheckBox { Text=text, Checked=value, Bounds=new Rectangle(0,y,600,28) };
            c.Controls.Add(b); return b;
        }
        private void SelectPage(int n)
        {
            for (int i=0;i<4;i++)
            {
                pages[i].Visible=i==n;
                Soft.Style(nav[i],i==n);
            }
        }
        public RulesForm(Rules r,bool preview=false)
        {
            original=r;
            Text="Правила подключения"; StartPosition=FormStartPosition.CenterParent;
            FormBorderStyle=FormBorderStyle.FixedDialog; MaximizeBox=false; MinimizeBox=false;
            AutoScaleDimensions=new SizeF(96,96); AutoScaleMode=AutoScaleMode.Dpi;
            BackColor=Palette.Background; ForeColor=Palette.Text; Font=new Font("Segoe UI",10);
            ClientSize=new Size(648,595);
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            string[] names={"Сайты","Клиент VPN","Адаптеры","Приложения"};
            for (int i=0;i<4;i++)
            {
                int n=i;
                nav[i]=Btn(this,names[i],24+((i+1)%4)*152,18,143,delegate { SelectPage(n); });
                pages[i]=new Panel { Bounds=new Rectangle(24,68,600,455) };
                Controls.Add(pages[i]);
            }

            apps=new AppEditor(r.Apps); pages[3].Controls.Add(apps);
            Panel p=pages[0];
            Note(p,"По одному домену в строке, например example.org. Поддомены входят в правило.",0,0,600,28);
            Note(p,"Включить VPN",0,37,292,24,true).ForeColor=Palette.Blue;
            Note(p,"Отключить VPN и включить zapret",306,37,294,24,true).ForeColor=Palette.Green;
            vpn=Field(p,string.Join("\r\n",r.Vpn),0,68,292,160);
            direct=Field(p,string.Join("\r\n",r.Direct),306,68,292,160);
            ask=Check(p,"Спрашивать перед отключением VPN по правилу сайта",238,r.AskDisconnect);
            sync=Check(p,"Добавлять сайты zapret в список службы list-general-user.txt",267,r.SyncList);
            Note(p,"Переключение действует на весь ПК, включая фоновые вкладки. Сайты вне списков сохраняют текущий режим.",0,303,595,48).ForeColor=Palette.Amber;
            Note(p,"Для правил нужно расширение Chrome или Edge. Включите режим разработчика в разделе «Расширения» и выберите «Загрузить распакованное расширение».",0,355,598,51);
            Btn(p,"Скопировать путь к расширению",0,413,301,delegate(object sender,EventArgs e){
                try { Clipboard.SetText(Path.Combine(Application.StartupPath,"extension")); ((Button)sender).Text="Путь скопирован"; }
                catch (Exception ex) { MessageBox.Show(this,ex.Message); }
            });

            p=pages[1];
            Note(p,"Клиент для приложений и сайтов",0,0,600,26,true);
            driver=new SoftChoice("Клиент VPN",new string[]{"AmneziaVPN 5  ·  кнопка подключения","VPN Windows  ·  сохранённый профиль","Другой клиент  ·  команды EXE","Вручную  ·  ждать переключения VPN"}) {Bounds=new Rectangle(0,34,596,40)};
            p.Controls.Add(driver);
            var tip=Note(p,"",0,73,594,67);
            Note(p,"Имя VPN-подключения Windows",0,150,600,26,true);
            profile=Field(p,r.Profile,0,181,596);
            Note(p,"Программа клиента (.exe)",0,221,600,26,true);
            path=Field(p,r.ProgramPath,0,252,596);
            Note(p,"Аргументы для подключения",0,293,295,25,true);
            Note(p,"Аргументы для отключения",306,293,290,25,true);
            on=Field(p,r.OnArgs,0,325,290);
            off=Field(p,r.OffArgs,306,325,290);
            Note(p,"Команды выполняются без повышения прав. Используйте доверенный клиент и сохранённый профиль. Не вводите пароли или ключи.",0,368,596,63).ForeColor=Palette.Amber;
            driver.SelectedIndexChanged+=delegate {
                profile.Enabled=driver.SelectedIndex==1;
                path.Enabled=on.Enabled=off.Enabled=driver.SelectedIndex==2;
                tip.Text=new string[]{
                    "Используется выбранный сервер Amnezia. Оставьте клиент на главном экране. При необходимости окно откроется. Поддерживаются русская и английская кнопки.",
                    "Введите имя подключения из параметров Windows. Учётные данные должны быть сохранены заранее.",
                    "Укажите полный путь к EXE и параметры из документации клиента. Сначала проверьте, что обе команды работают без прав администратора.",
                    "Браузер подождёт, пока вы сами переключите VPN. Службой zapret по-прежнему управляет приложение."}[driver.SelectedIndex];
            };
            driver.SelectedIndex=Array.IndexOf(modes,r.Driver);
            p=pages[2];
            Note(p,"Активные адаптеры",0,0,600,25,true);
            var list=new ListBox { Bounds=new Rectangle(0,32,596,133), BorderStyle=BorderStyle.None,
                BackColor=Palette.Card,ForeColor=Palette.Text,HorizontalScrollbar=true };
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up && n.NetworkInterfaceType!=NetworkInterfaceType.Loopback))
                list.Items.Add(nic.Name+"   ·   "+nic.Description+"   ·   "+(Detector.IsVpn(nic.Name,nic.Description,nic.NetworkInterfaceType,r) && Detector.HasAddress(nic) ? "VPN" : "пропуск"));
            p.Controls.Add(list);
            Note(p,"Укажите имена из первого столбца, по одному в строке. Чтобы увидеть адаптер VPN, подключитесь и откройте настройки заново.",0,171,600,48);
            Note(p,"Считать VPN",0,229,284,23,true); Note(p,"Всегда игнорировать",306,229,292,23,true);
            add=Field(p,string.Join("\r\n",r.Include),0,260,290,97);
            skip=Field(p,string.Join("\r\n",r.Ignore),306,260,290,97);
            proxy=Check(p,"Считать включённый системный прокси Windows активным VPN",368,r.SystemProxy);
            Note(p,"Для клиентов в режиме прокси. Обычный рабочий прокси тоже будет учитываться. Прокси внутри отдельного браузера не определяется.",0,402,596,47);
            Btn(this,"Отмена",330,538,122,delegate { Close(); });
            Soft.Button(this,"Сохранить",462,538,158,SaveRules,true).Enabled=!preview;
            SelectPage(3);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            NativeMethods.ApplyDarkTitleBar(Handle,Palette.Background);
        }

        private static string[] Lines(TextBox field)
        {
            return field.Lines.Select(l=>l.Trim()).Where(l=>l.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }
        private void SaveRules(object sender, EventArgs e)
        {
            try
            {
                var r=new Rules { Apps=apps.Rules,Vpn=Rules.Domains(vpn.Text), Direct=Rules.Domains(direct.Text),
                    Include=Lines(add), Ignore=Lines(skip), SystemProxy=proxy.Checked,
                    SyncList=sync.Checked, AskDisconnect=ask.Checked, Driver=modes[driver.SelectedIndex],
                    Profile=profile.Text.Trim(), ProgramPath=path.Text.Trim().Trim('"'), OnArgs=on.Text, OffArgs=off.Text };
                r.Validate();
                HostList.Save(original,r);
                Result=r; DialogResult=DialogResult.OK;
            }
            catch(Exception ex) { MessageBox.Show(this,ex.Message,"Проверьте настройки",MessageBoxButtons.OK,MessageBoxIcon.Warning); }
        }
    }
}
