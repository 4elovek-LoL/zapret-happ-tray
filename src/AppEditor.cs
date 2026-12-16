using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace ZapretHappTray
{
    internal static class Soft
    {
        public static Font Font(float size,bool bold=false)
        {
            return new Font(bold ? "Segoe UI Semibold":"Segoe UI",size);
        }
        public static Label Text(Control c,string text,int x,int y,int w,int h,bool head=false)
        {
            var l=new Label { Text=text,Bounds=new Rectangle(x,y,w,h),UseMnemonic=false,
                AutoEllipsis=true,ForeColor=head ? Palette.Text : Palette.Muted,
                Font=Font(head ? 11f : 9.5f,head),TextAlign=ContentAlignment.MiddleLeft };
            c.Controls.Add(l); return l;
        }
        public static RoundedButton Button(Control c,string title,int x,int y,int width,EventHandler click,bool primary=false)
        {
            var b=new RoundedButton {Text=title,Bounds=new Rectangle(x,y,width,37),Radius=13,Font=Font(9.75f,true)};
            Style(b,primary);
            b.Click+=click; c.Controls.Add(b); return b;
        }
        public static void Style(RoundedButton b,bool active)
        {
            b.FillColor=active ? Palette.ButtonPrimary : Palette.Card;
            b.TextEnabledColor=active ? Palette.ButtonText : Palette.TextSoft;
            b.HoverColor=active ? Palette.ButtonPrimaryHover : Palette.CardHover;
            b.PressedColor=active ? Palette.ButtonPrimaryPressed : Palette.Border;
            b.Invalidate();
        }
        public static Panel Surface(Control owner,int x,int y,int w,int h,Color color)
        {
            var p=new Panel {Bounds=new Rectangle(x,y,w,h), BackColor=color};
            EventHandler round=delegate {
                using(var gp=UiDrawing.RoundedRect(new RectangleF(0,0,p.Width,p.Height),14f))
                { var old=p.Region; p.Region=new Region(gp); if(old!=null) old.Dispose(); }
            };
            round(null,EventArgs.Empty); p.Resize+=round; owner.Controls.Add(p);return p;
        }
        public static void Draw(Graphics g,string s,Font f,Rectangle r,Color color,bool middle=false,bool path=false)
        {
            TextRenderer.DrawText(g,s,f,r,color,TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|
                TextFormatFlags.SingleLine|TextFormatFlags.NoPadding|(middle ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left)|
                (path ? TextFormatFlags.PathEllipsis : TextFormatFlags.EndEllipsis));
        }
    }

    internal class SoftChoice : Button
    {
        readonly ContextMenuStrip menu;
        int selected=-1;
        bool hover;
        public event EventHandler SelectedIndexChanged;
        public int SelectedIndex
        {
            get { return selected; }
            set
            {
                selected=value>=0 && value<menu.Items.Count ? value : 0;
                Text=menu.Items[selected].Text;
                for(int i=0;i<menu.Items.Count;i++) ((ToolStripMenuItem)menu.Items[i]).Checked=i==selected;
                Invalidate();
                if(SelectedIndexChanged!=null) SelectedIndexChanged(this,EventArgs.Empty);
            }
        }
        public SoftChoice(string caption,string[] values)
        {
            AccessibleName=caption; FlatStyle=FlatStyle.Flat; FlatAppearance.BorderSize=0;
            Cursor=Cursors.Hand; DoubleBuffered=true;
            menu=new ContextMenuStrip { Renderer=new DarkMenuRenderer(),BackColor=Palette.Card,
                ForeColor=Palette.Text,Font=Soft.Font(10), ShowCheckMargin=true,ShowImageMargin=false };
            for(int i=0;i<values.Length;i++)
            {
                int index=i;
                var item=new ToolStripMenuItem(values[i]);
                item.Padding=new Padding(7,7,7,7);
                item.Click+=delegate { SelectedIndex=index; };
                menu.Items.Add(item);
            }
        }
        protected override void OnMouseEnter(EventArgs e) { hover=true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover=false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnClick(EventArgs e)
        {
            menu.MinimumSize=new Size(Width,0);
            menu.Show(this,0,Height+2);
            menu.Items[selected].Select();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics; g.Clear(Palette.Background); g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var shape=UiDrawing.RoundedRect(new RectangleF(1,1,Width-2,Height-2),13))
            using(var b=new SolidBrush(hover?Palette.CardHover:Palette.Card))
            using(var pen=new Pen(Palette.Accent,1.6f))
            {
                g.FillPath(b,shape);
                if(Focused && ShowFocusCues) g.DrawPath(pen,shape);
                int x=Width-24, y=Height/2;
                g.DrawLines(pen,new[]{new Point(x-5,y-2),new Point(x,y+3),new Point(x+5,y-2)});
            }
            Soft.Draw(g,Text,Font,new Rectangle(16,0,Width-60,Height),Palette.Text);
        }
        protected override void Dispose(bool disposing) { if(disposing && menu!=null) menu.Dispose(); base.Dispose(disposing); }
    }

    internal class SoftDialog : Form
    {
        public SoftDialog(string name,int w,int h)
        {
            Text=name; StartPosition=FormStartPosition.CenterParent;
            FormBorderStyle=FormBorderStyle.FixedDialog; MaximizeBox=false; MinimizeBox=false;
            AutoScaleDimensions=new SizeF(96,96); AutoScaleMode=AutoScaleMode.Dpi;
            BackColor=Palette.Background; ForeColor=Palette.Text; Font=Soft.Font(10);
            ClientSize=new Size(w,h); ShowInTaskbar=false; DoubleBuffered=true;
            KeyPreview=true;
            KeyDown+=delegate(object sender,KeyEventArgs e){ if(e.KeyCode==Keys.Escape) Close(); };
        }
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e); NativeMethods.ApplyDarkTitleBar(Handle,Palette.Background);
        }
    }

    // One row per executable path, regardless of how many instances are open.
    internal class AppList : ListBox
    {
        private readonly Font title=Soft.Font(10.25f,true), small=Soft.Font(9f), mark=Soft.Font(12,true);
        public AppList()
        {
            DrawMode=DrawMode.OwnerDrawFixed; BorderStyle=BorderStyle.None;
            IntegralHeight=false; ItemHeight=60; BackColor=Palette.Background;
            ForeColor=Palette.Text; AccessibleName="Список приложений";
        }
        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if(e.Index<0 || e.Index>=Items.Count) return;
            var a=Items[e.Index] as AppRule;
            string file=a==null ? (string)Items[e.Index] : a.File;
            bool selected=(e.State&DrawItemState.Selected)!=0;
            bool enabled=a==null || a.Enabled;
            var g=e.Graphics; var r=e.Bounds;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            float k=r.Height/60f;
            int side=(int)(36*k), x=(int)(60*k), y=r.Y+(r.Height-side)/2;
            Color tone=!enabled ? Palette.Dim : a==null ? Palette.Blue : a.Mode=="vpn" ? Palette.Accent : Palette.Green;
            using(var blank=new SolidBrush(BackColor)) g.FillRectangle(blank,r);
            using(var shape=UiDrawing.RoundedRect(new RectangleF(0,r.Y+2,r.Width-2,r.Height-4),14*k))
            using(var b=new SolidBrush(selected ? Palette.CardHover : Palette.Card))
            {
                g.FillPath(b,shape);
                if(selected) using(var pen=new Pen(Palette.Accent,1.3f)) g.DrawPath(pen,shape);
            }
            using(var shape=UiDrawing.RoundedRect(new RectangleF(12*k,y,side,side),12*k))
            using(var b=new SolidBrush(Color.FromArgb(35,tone))) g.FillPath(b,shape);
            string name=Path.GetFileName(file);
            Soft.Draw(g,name.Substring(0,1).ToUpperInvariant(),mark,new Rectangle((int)(12*k),y,side,side),tone,true);
            int right=a==null ? 12 : (int)(102*k);
            Soft.Draw(g,name,title,new Rectangle(x,r.Y+(int)(6*k),r.Width-x-right,(int)(24*k)),enabled ? Palette.Text : Palette.Muted);
            string sub=a==null ? file : RuleDialog.Condition(a.When)+"   ·   Затем "+RuleDialog.Outcome(a.After);
            Soft.Draw(g,sub,small,new Rectangle(x,r.Y+(int)(29*k),r.Width-x-12,(int)(23*k)),Palette.Muted,false,a==null);
            if(a!=null) Soft.Draw(g,!enabled?"Выкл.":a.Mode=="vpn"?"VPN":"zapret",title,
                new Rectangle(r.Width-right,r.Y+(int)(6*k),right-6,(int)(24*k)),tone,true);
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing) { title.Dispose(); small.Dispose(); mark.Dispose(); }
            base.Dispose(disposing);
        }
    }

    internal sealed class ProcessPicker : SoftDialog
    {
        readonly AppList list=new AppList();
        readonly TextBox query=new TextBox();
        readonly Label count;
        readonly RoundedButton choose;
        string[] paths=new string[0];
        readonly CheckBox background = new CheckBox { Text="Только фоновые",Bounds=new Rectangle(390,50,192,28) };
        HashSet<string> windows=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public string Selected;
        public ProcessPicker() : base("Запущенные приложения",600,560)
        {
            Soft.Text(this,"Окна и фоновые процессы",24,14,340,36,true).Font=Soft.Font(15,true);
            Soft.Text(this,"Поиск по имени или пути к файлу",24,53,338,22);
            background.CheckedChanged+=delegate { Filter(); };
            Controls.Add(background); background.BringToFront();
            var search=Soft.Surface(this,24,81,425,38,Palette.Card);
            query.Bounds=new Rectangle(14,9,395,23); query.BackColor=Palette.Card;
            query.ForeColor=Palette.Text; query.BorderStyle=BorderStyle.None;
            query.AccessibleName="Поиск по имени или пути"; search.Controls.Add(query);
            query.TextChanged+=delegate { Filter(); };
            Soft.Button(this,"Обновить",460,81,116,delegate { Reload(); });
            list.Bounds=new Rectangle(24,132,552,360);
            Controls.Add(list);
            count=Soft.Text(this,"",24,501,268,37);
            Soft.Button(this,"Отмена",309,501,117,delegate { Close(); });
            choose=Soft.Button(this,"Выбрать",436,501,140,delegate { Pick(); },true);
            list.DoubleClick+=delegate { Pick(); };
            list.SelectedIndexChanged+=delegate { choose.Enabled=list.SelectedIndex>=0; };
            query.KeyDown+=delegate(object sender,KeyEventArgs e) {
                if(e.KeyCode==Keys.Down && list.Items.Count>0) {list.Focus();e.SuppressKeyPress=true;}
            };
            AcceptButton=choose; Reload();
            Shown+=delegate { query.Focus(); };
        }
        void Pick()
        {
            if(list.SelectedIndex<0) return;
            Selected=(string)list.SelectedItem; DialogResult=DialogResult.OK;
        }
        void Reload()
        {
            var snapshot=AppSnapshot.Capture(null);
            windows=snapshot.Visible;
            paths=snapshot.Running
                .Where(p=>!p.Equals(Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))
                .OrderBy(p=>Path.GetFileName(p),StringComparer.OrdinalIgnoreCase).ToArray();
            Filter();
        }
        void Filter()
        {
            list.BeginUpdate(); list.Items.Clear();
            foreach(var path in paths)
                if((!background.Checked || !windows.Contains(path)) && path.IndexOf(query.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0) list.Items.Add(path);
            if(list.Items.Count>0) list.SelectedIndex=0;
            choose.Enabled=list.Items.Count>0;
            list.EndUpdate();
            count.Text=list.Items.Count==0 ? "Совпадений нет" : "Найдено приложений   "+list.Items.Count;
        }
    }

    internal sealed class RuleDialog : SoftDialog
    {
        static readonly string[] when={"running","active","background"}, modes={"vpn","direct"}, endings={"restore","keep","vpn","direct"};
        public static string Condition(string s) { return s=="active"?"Окно активно":s=="background"?"В фоне":"Пока запущено"; }
        public static string Outcome(string s) { return s=="restore"?"вернуть прежний режим":s=="keep"?"оставить как есть":s=="vpn"?"включить VPN":"включить zapret"; }
        public readonly AppRule Rule;
        SoftChoice Drop(string caption,int y,string[] values,int index)
        {
            Soft.Text(this,caption,24,y,495,24,true);
            var b=new SoftChoice(caption,values) {Bounds=new Rectangle(24,y+30,494,41)};
            b.SelectedIndex=index; Controls.Add(b); return b;
        }
        public RuleDialog(AppRule source) : base("Правило приложения",544,498)
        {
            Rule=source.Copy();
            Soft.Text(this,Rule.Name,24,14,496,35,true).Font=Soft.Font(15,true);
            var file=Soft.Text(this,Rule.File,24,51,496,26);
            file.AutoEllipsis=true;
            var cond=Drop("Когда применять",90,new[]{"Пока запущено, включая работу в фоне","Только когда окно активно","Только в фоне или в свёрнутом виде"},Array.IndexOf(when,Rule.When));
            var target=Drop("Какой режим включить",174,new[]{"VPN  ·  остановить zapret","Zapret  ·  отключить VPN"},Array.IndexOf(modes,Rule.Mode));
            var end=Drop("Когда условие перестанет выполняться",258,new[]{"Вернуть прежний режим","Оставить текущий режим","Включить VPN","Отключить VPN и включить zapret"},Array.IndexOf(endings,Rule.After));
            var active=new CheckBox { Text="Правило включено",Checked=Rule.Enabled,Bounds=new Rectangle(24,340,460,30) };
            Controls.Add(active);
            Soft.Text(this,"Правило переключает сеть на всём ПК. Отключение VPN произойдёт без дополнительного запроса.",24,375,495,48).ForeColor=Palette.Amber;
            Soft.Button(this,"Отмена",240,439,120,delegate { Close(); });
            Soft.Button(this,"Готово",372,439,146,delegate {
                Rule.Enabled=active.Checked; Rule.When=when[cond.SelectedIndex];
                Rule.Mode=modes[target.SelectedIndex]; Rule.After=endings[end.SelectedIndex];
                DialogResult=DialogResult.OK;
            },true);
        }
    }

    internal sealed class AppEditor : Panel
    {
        readonly AppList list=new AppList();
        readonly RoundedButton edit,remove,up,down;
        readonly Label empty;
        public AppRule[] Rules { get { return list.Items.Cast<AppRule>().ToArray(); } }

        public AppEditor(AppRule[] apps)
        {
            Size=new Size(600,455); BackColor=Palette.Background;
            Soft.Button(this,"+   Из запущенных",0,4,220,delegate {
                using(var picker=new ProcessPicker())
                    if(picker.ShowDialog(FindForm())==DialogResult.OK) Add(picker.Selected);
            },true);
            Soft.Button(this,"Выбрать файл .exe",230,4,198,delegate {
                using(var dialog=new OpenFileDialog {Title="Выберите приложение",Filter="Приложения (*.exe)|*.exe",CheckFileExists=true,RestoreDirectory=true})
                    if(dialog.ShowDialog(FindForm())==DialogResult.OK) Add(dialog.FileName);
            });
            Soft.Text(this,"Порядок правил",0,54,566,28,true);
            list.Bounds=new Rectangle(0,91,598,240);
            list.DoubleClick+=delegate { Edit(list.SelectedIndex,null); };
            list.KeyDown+=delegate(object sender,KeyEventArgs e) { if(e.KeyCode==Keys.Enter) Edit(list.SelectedIndex,null); };
            Controls.Add(list);
            empty=Soft.Text(this,"Выберите работающую программу или файл на диске.\r\nЗдесь появятся условия переключения.",0,93,598,230);
            empty.BackColor=Palette.Card; empty.TextAlign=ContentAlignment.MiddleCenter;
            using(var gp=UiDrawing.RoundedRect(new RectangleF(0,0,empty.Width,empty.Height),18f)) empty.Region=new Region(gp);
            empty.Font=Soft.Font(10.5f);
            empty.BringToFront();
            edit=Soft.Button(this,"Изменить",0,346,139,delegate { Edit(list.SelectedIndex,null); });
            remove=Soft.Button(this,"Удалить",147,346,129,delegate {
                int i=list.SelectedIndex; if(i<0) return;
                list.Items.RemoveAt(i);
                if(list.Items.Count>0) list.SelectedIndex=Math.Min(i,list.Items.Count-1);
                UpdateButtons();
            });
            up=Soft.Button(this,"↑   Выше",351,346,119,delegate { MoveBy(-1); });
            down=Soft.Button(this,"↓   Ниже",478,346,120,delegate { MoveBy(1); });
            Soft.Text(this,"Первое подходящее правило действует на весь ПК и имеет приоритет над сайтами. После изменений нажмите «Сохранить».",0,397,598,52);
            list.SelectedIndexChanged+=delegate { UpdateButtons(); };
            foreach(var row in apps) list.Items.Add(row.Copy());
            if(apps.Length>0) list.SelectedIndex=0;
            UpdateButtons();
        }
        void UpdateButtons()
        {
            int i=list.SelectedIndex;
            up.Enabled=i>0; down.Enabled=i>=0 && i+1<list.Items.Count;
            edit.Enabled=remove.Enabled=i>=0;
            empty.Visible=list.Items.Count==0; list.Visible=list.Items.Count>0;
        }
        void Add(string path) { Edit(-1,new AppRule { File=path }); }
        void Edit(int i,AppRule added)
        {
            if(i<0 && added==null) return;
            using(var dlg=new RuleDialog(added ?? (AppRule)list.Items[i]))
            {
                if(dlg.ShowDialog(FindForm())!=DialogResult.OK) return;
                if(Rules.Where((r,k)=>k!=i).Any(r=>r.When==dlg.Rule.When && string.Equals(r.File,dlg.Rule.File,StringComparison.OrdinalIgnoreCase)))
                {
                    MessageBox.Show(this,"Такое условие уже задано. Выберите существующее правило и нажмите «Изменить».","Правила"); return;
                }
                if(i<0) i=list.Items.Add(dlg.Rule); else list.Items[i]=dlg.Rule;
                list.SelectedIndex=i; UpdateButtons(); list.Invalidate();
            }
        }
        void MoveBy(int offset)
        {
            int i=list.SelectedIndex, j=i+offset;
            if(i<0 || j<0 || j>=list.Items.Count) return;
            var item=list.Items[i]; list.Items.RemoveAt(i); list.Items.Insert(j,item); list.SelectedIndex=j;
            UpdateButtons();
        }
    }
}
