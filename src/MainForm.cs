using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace ZapretHappTray
{
    internal sealed class MainForm : Form
    {
        private readonly bool _startMinimized;
        private readonly EventWaitHandle _showEvent;
        private readonly AppSettings _settings;

        private ZapretMonitor _monitor;
        private readonly bool _preview;
        private readonly EventWaitHandle _active;
        private Rules _rules;

        private void EditRules()
        {
            using (RulesForm form = new RulesForm(_rules,_preview))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                _rules = form.Result;
                _monitor.Configure(_rules);
                AppLog.Write("Правила сохранены. Приложений — {0}, сайтов — {1}.", _rules.Apps.Length, _rules.Vpn.Length + _rules.Direct.Length);
            }
        }
        private NotifyIcon _tray;
        private ContextMenuStrip _menu;
        private ToolStripMenuItem _miVpn;
        private ToolStripMenuItem _miZapret;
        private ToolStripMenuItem _miOpen;
        private ToolStripMenuItem _miAuto;
        private ToolStripMenuItem _miManual;
        private ToolStripMenuItem _miStartup;
        private ToolStripMenuItem _miLog;
        private ToolStripMenuItem _miExit;
        private System.Windows.Forms.Timer _uiTimer;
        private ToolTip _toolTip;
        private Thread _showThread;
        private readonly Dictionary<string, Icon> _trayIcons = new Dictionary<string, Icon>();

        private Label _vpnDot;
        private Label _vpnValue;
        private Label _vpnSub;
        private Label _zapretDot;
        private Label _zapretValue;
        private Label _zapretSub;
        private Label _hint;
        private ToggleSwitch _autoSwitch;
        private ToggleSwitch _startupSwitch;
        private RoundedButton _btnPrimary;
        private RoundedButton _btnLog;
        private RoundedButton _btnHide;
        private LogView _logView;

        private bool _startupEnabled;
        private bool _allowVisible;
        private bool _exiting;
        private bool _hideHintShown;
        private int _lastLogVersion = -1;
        private string _trayIconKey = string.Empty;
        private string _primaryStyleKey = string.Empty;
        private string _lastPrimaryTip = string.Empty;
        private string _lastTrayText = string.Empty;

        public MainForm(bool startMinimized, EventWaitHandle showEvent, bool preview)
        {
            _startMinimized = startMinimized;
            _showEvent = showEvent;
            _allowVisible = !startMinimized;

            _preview = preview;
            AppLog.Preview = preview;
            _settings = AppSettings.Load();
            _rules = Rules.Load();
            if (!preview)
            {
                _active = new EventWaitHandle(false, EventResetMode.ManualReset, Rules.AutoEvent);
                if (_settings.AutoMode) _active.Set(); else _active.Reset();
            }
            if (preview)
            {
                _startupEnabled = _settings.StartWithWindows;
            }
            else
            {
                SyncStartupSetting();
            }

            BuildUi();
            BuildTray();

            _monitor = new ZapretMonitor("zapret", _settings.AutoMode, preview, _rules);

            AppLog.Write(
                "Приложение запущено. Автопереключение: {0}; автозапуск: {1}.",
                _monitor.AutoMode ? "включено" : "выключено",
                _startupEnabled ? "включён" : "выключен");

            _uiTimer = new System.Windows.Forms.Timer();
            _uiTimer.Interval = 400;
            _uiTimer.Tick += delegate { RefreshUi(); };
            _uiTimer.Start();

            _showThread = new Thread(ShowEventLoop);
            _showThread.IsBackground = true;
            _showThread.Name = "ZapretHappTrayShow";
            _showThread.Start();

            RefreshUi();
        }

        protected override void SetVisibleCore(bool value)
        {
            if (!_allowVisible)
            {
                if (!IsHandleCreated)
                {
                    CreateHandle();
                }
                value = false;
            }
            base.SetVisibleCore(value);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            NativeMethods.ApplyDarkTitleBar(Handle, Palette.Background);
        }

        private void SyncStartupSetting()
        {
            bool installed = StartupTask.IsInstalled();
            string error;
            if (_settings.StartWithWindows)
            {
                if (!installed || _settings.TaskVersion < StartupTask.TaskSchemaVersion)
                {
                    if (StartupTask.Enable(out error))
                    {
                        _settings.TaskVersion = StartupTask.TaskSchemaVersion;
                    }
                    else
                    {
                        AppLog.Write("Не удалось включить автозапуск: " + error);
                    }
                }
            }
            else if (!_settings.StartWithWindows && installed)
            {
                if (!StartupTask.Disable(out error))
                {
                    AppLog.Write("Не удалось выключить автозапуск: " + error);
                }
            }

            _startupEnabled = StartupTask.IsInstalled();
            if (_settings.StartWithWindows != _startupEnabled)
            {
                _settings.StartWithWindows = _startupEnabled;
            }
            if (!_preview) _settings.Save();
        }

        private static Label MakeLabel(
            string text,
            int x,
            int y,
            int width,
            int height,
            Font font,
            Color foreColor,
            Color backColor)
        {
            Label label = new Label();
            label.Text = text;
            label.Location = new Point(x, y);
            label.Size = new Size(width, height);
            label.Font = font;
            label.ForeColor = foreColor;
            label.BackColor = backColor;
            label.AutoSize = false;
            label.UseMnemonic = false;
            label.TextAlign = ContentAlignment.MiddleLeft;
            return label;
        }

        private static void ApplyRoundedRegion(Control control, float radius)
        {
            using (GraphicsPath path = UiDrawing.RoundedRect(
                new RectangleF(0f, 0f, control.Width, control.Height),
                radius))
            {
                control.Region = new Region(path);
            }
        }

        private void AddCard(
            Point location,
            string titleText,
            out Label dot,
            out Label value,
            out Label subtitle)
        {
            Panel card = new Panel();
            card.Location = location;
            card.Size = new Size(250, 96);
            card.BackColor = Palette.Card;
            ApplyRoundedRegion(card, 19f);
            Controls.Add(card);

            dot = MakeLabel(
                "●",
                12,
                10,
                24,
                24,
                new Font("Segoe UI", 14f, FontStyle.Regular, GraphicsUnit.Point),
                Palette.Dim,
                Palette.Card);
            dot.TextAlign = ContentAlignment.MiddleCenter;
            card.Controls.Add(dot);

            Label title = MakeLabel(
                titleText,
                38,
                12,
                198,
                20,
                new Font("Segoe UI", 9f, FontStyle.Regular, GraphicsUnit.Point),
                Palette.Muted,
                Palette.Card);
            card.Controls.Add(title);

            value = MakeLabel(
                "—",
                16,
                34,
                218,
                30,
                new Font("Segoe UI", 14f, FontStyle.Bold, GraphicsUnit.Point),
                Palette.Text,
                Palette.Card);
            card.Controls.Add(value);

            subtitle = MakeLabel(
                string.Empty,
                16,
                69,
                218,
                18,
                new Font("Segoe UI", 8.25f, FontStyle.Regular, GraphicsUnit.Point),
                Palette.Dim,
                Palette.Card);
            subtitle.AutoEllipsis = true;
            card.Controls.Add(subtitle);
        }

        private void BuildUi()
        {
            SuspendLayout();

            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = Palette.Background;
            ForeColor = Palette.Text;
            ClientSize = new Size(560, 648);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Text = "Zapret × VPN";
            DoubleBuffered = true;
            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
            }

            Font titleFont = Soft.Font(20f,true);
            Label title = MakeLabel(
                "Zapret × VPN",
                24,
                12,
                400,
                40,
                titleFont,
                Palette.Text,
                Palette.Background);
            title.Width = 318;
            Controls.Add(title);
            RoundedButton rules = new RoundedButton();
            rules.Location = new Point(336, 20);
            rules.Size = new Size(200, 40);
            rules.Text = "Приложения и сайты";
            rules.TextEnabledColor = Palette.ButtonText;
            rules.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            rules.FillColor = Palette.ButtonPrimary;
            rules.HoverColor = Palette.ButtonPrimaryHover;
            rules.PressedColor = Palette.ButtonPrimaryPressed;
            rules.Click += delegate { EditRules(); };
            Controls.Add(rules);

            Label subtitle = MakeLabel(
                "Автоматическое переключение сети",
                25,
                52,
                300,
                20,
                new Font("Segoe UI", 9f, FontStyle.Regular, GraphicsUnit.Point),
                Palette.Muted,
                Palette.Background);
            Controls.Add(subtitle);

            AddCard(new Point(24, 82), "VPN", out _vpnDot, out _vpnValue, out _vpnSub);
            AddCard(new Point(286, 82), "Zapret", out _zapretDot, out _zapretValue, out _zapretSub);

            _hint = MakeLabel(
                string.Empty,
                24,
                190,
                512,
                42,
                new Font("Segoe UI", 9.25f, FontStyle.Regular, GraphicsUnit.Point),
                Palette.Muted,
                Palette.Background);
            _hint.TextAlign = ContentAlignment.TopLeft;
            Controls.Add(_hint);

            Controls.Add(MakeLabel(
                "Автопереключение",
                24,
                240,
                430,
                22,
                new Font("Segoe UI", 10f, FontStyle.Bold, GraphicsUnit.Point),
                Palette.Text,
                Palette.Background));
            Controls.Add(MakeLabel(
                "Следить за VPN и применять правила приложений и сайтов",
                24,
                262,
                430,
                18,
                new Font("Segoe UI", 8.5f, FontStyle.Regular, GraphicsUnit.Point),
                Palette.Muted,
                Palette.Background));

            _autoSwitch = new ToggleSwitch();
            _autoSwitch.Location = new Point(486, 245);
            _autoSwitch.CheckedChanged += delegate
            {
                SetAutoModeFromUi(_autoSwitch.Checked);
            };
            Controls.Add(_autoSwitch);

            Controls.Add(MakeLabel(
                "Запускать при входе в Windows",
                24,
                292,
                430,
                22,
                new Font("Segoe UI", 10f, FontStyle.Bold, GraphicsUnit.Point),
                Palette.Text,
                Palette.Background));
            Controls.Add(MakeLabel(
                "Скрыто в трее, без окна",
                24,
                314,
                430,
                18,
                new Font("Segoe UI", 8.5f, FontStyle.Regular, GraphicsUnit.Point),
                Palette.Muted,
                Palette.Background));

            _startupSwitch = new ToggleSwitch();
            _startupSwitch.Location = new Point(486, 297);
            _startupSwitch.CheckedChanged += delegate
            {
                ApplyStartupDesired(_startupSwitch.Checked);
            };
            _startupSwitch.Enabled = !_preview;
            Controls.Add(_startupSwitch);

            _btnPrimary = new RoundedButton();
            _btnPrimary.Location = new Point(24, 346);
            _btnPrimary.Size = new Size(264, 40);
            _btnPrimary.Font = new Font("Segoe UI", 9.75f, FontStyle.Bold, GraphicsUnit.Point);
            _btnPrimary.Text = "Запустить zapret";
            _btnPrimary.Click += delegate { OnPrimaryClick(); };
            Controls.Add(_btnPrimary);

            _btnLog = new RoundedButton();
            _btnLog.Location = new Point(296, 346);
            _btnLog.Size = new Size(120, 40);
            _btnLog.Font = new Font("Segoe UI", 9.25f, FontStyle.Regular, GraphicsUnit.Point);
            _btnLog.Text = "Журнал";
            ApplyNeutralButtonStyle(_btnLog);
            _btnLog.Click += delegate { OpenLogFile(); };
            Controls.Add(_btnLog);

            _btnHide = new RoundedButton();
            _btnHide.Location = new Point(424, 346);
            _btnHide.Size = new Size(112, 40);
            _btnHide.Font = new Font("Segoe UI", 9.25f, FontStyle.Regular, GraphicsUnit.Point);
            _btnHide.Text = "В трей";
            ApplyNeutralButtonStyle(_btnHide);
            _btnHide.Click += delegate { HideToTray(); };
            Controls.Add(_btnHide);

            Controls.Add(MakeLabel(
                "Последние события",
                24,
                402,
                300,
                22,
                new Font("Segoe UI", 10f, FontStyle.Bold, GraphicsUnit.Point),
                Palette.Text,
                Palette.Background));
            Label logHint = MakeLabel(
                "в реальном времени",
                312,
                403,
                224,
                20,
                new Font("Segoe UI", 8.25f, FontStyle.Regular, GraphicsUnit.Point),
                Palette.Dim,
                Palette.Background);
            logHint.TextAlign = ContentAlignment.MiddleRight;
            Controls.Add(logHint);

            Panel logBack = new Panel();
            logBack.Location = new Point(24, 428);
            logBack.Size = new Size(512, 176);
            logBack.BackColor = Palette.LogBackground;
            ApplyRoundedRegion(logBack, 18f);
            Controls.Add(logBack);

            _logView = new LogView();
            _logView.Dock = DockStyle.Fill;
            logBack.Controls.Add(_logView);

            Label footer = MakeLabel(
                "Zapret × VPN  2.1     ·     Один режим для всего компьютера",
                24,
                616,
                512,
                18,
                new Font("Segoe UI", 8f, FontStyle.Regular, GraphicsUnit.Point),
                Palette.Dim,
                Palette.Background);
            Controls.Add(footer);

            _toolTip = new ToolTip();
            _lastLogVersion = -1;

            ResumeLayout(false);
            PerformLayout();
        }

        private static void ApplyNeutralButtonStyle(RoundedButton button)
        {
            button.FillColor = Palette.ButtonNeutral;
            button.HoverColor = Palette.ButtonNeutralHover;
            button.PressedColor = Palette.ButtonNeutralPressed;
            button.TextEnabledColor = Palette.TextSoft;
            button.BorderColor = Palette.Border;
            button.ShowBorder = true;
            button.Invalidate();
        }

        private void ApplyPrimaryButtonStyle(bool danger)
        {
            if (danger)
            {
                _btnPrimary.FillColor = Palette.ButtonDanger;
                _btnPrimary.HoverColor = Palette.ButtonDangerHover;
                _btnPrimary.PressedColor = Palette.ButtonDangerPressed;
            }
            else
            {
                _btnPrimary.FillColor = Palette.ButtonPrimary;
                _btnPrimary.HoverColor = Palette.ButtonPrimaryHover;
                _btnPrimary.PressedColor = Palette.ButtonPrimaryPressed;
            }
            _btnPrimary.TextEnabledColor = Palette.ButtonText;
            _btnPrimary.ShowBorder = false;
            _btnPrimary.Invalidate();
        }

        private void BuildTray()
        {
            _menu = new ContextMenuStrip();
            _menu.RenderMode = ToolStripRenderMode.Professional;
            _menu.Renderer = new DarkMenuRenderer();
            _menu.BackColor = Palette.Card;
            _menu.ForeColor = Palette.Text;
            _menu.ShowImageMargin = false;
            _menu.ShowCheckMargin = true;
            _menu.Font = new Font("Segoe UI", 9f, FontStyle.Regular, GraphicsUnit.Point);
            _menu.Padding = new Padding(2, 4, 2, 4);

            _miVpn = new ToolStripMenuItem("VPN: проверка");
            _miVpn.Enabled = false;
            _miZapret = new ToolStripMenuItem("Zapret: проверка");
            _miZapret.Enabled = false;

            _miOpen = new ToolStripMenuItem("Открыть окно");
            _miOpen.Font = new Font("Segoe UI", 9f, FontStyle.Bold, GraphicsUnit.Point);
            _miOpen.Click += delegate { ShowFromTray(); };

            _miAuto = new ToolStripMenuItem("Автопереключение");
            _miAuto.Click += delegate { SetAutoModeFromUi(!_monitor.AutoMode); };

            _miManual = new ToolStripMenuItem("Остановить zapret");
            _miManual.Click += delegate { OnManualFromMenu(); };

            _miStartup = new ToolStripMenuItem("Запускать при входе в Windows");
            _miStartup.Click += delegate { ToggleStartupFromMenu(); };

            _miLog = new ToolStripMenuItem("Открыть журнал");
            _miLog.Click += delegate { OpenLogFile(); };

            _miExit = new ToolStripMenuItem("Выход");
            _miExit.Click += delegate { ExitApplication(); };

            _menu.Items.AddRange(new ToolStripItem[]
            {
                _miVpn,
                _miZapret,
                new ToolStripSeparator(),
                _miOpen,
                new ToolStripMenuItem("Приложения и сайты", null, delegate { EditRules(); }),
                _miAuto,
                _miManual,
                new ToolStripSeparator(),
                _miStartup,
                _miLog,
                new ToolStripSeparator(),
                _miExit
            });
            _menu.Opening += delegate { RefreshUi(); };

            _tray = new NotifyIcon();
            _tray.Icon = GetTrayIcon("slate");
            _tray.Text = "Zapret × VPN";
            _tray.ContextMenuStrip = _menu;
            _tray.Visible = true;
            _tray.DoubleClick += delegate { ShowFromTray(); };
            _lastTrayText = _tray.Text;
        }

        private Icon GetTrayIcon(string key)
        {
            Icon icon;
            if (_trayIcons.TryGetValue(key, out icon))
            {
                return icon;
            }
            Color color;
            switch (key)
            {
                case "green":
                    color = Palette.Green;
                    break;
                case "blue":
                    color = Palette.Blue;
                    break;
                case "amber":
                    color = Palette.Amber;
                    break;
                case "red":
                    color = Palette.Red;
                    break;
                default:
                    key = "slate";
                    color = Palette.Dim;
                    break;
            }
            if (_trayIcons.TryGetValue(key, out icon))
            {
                return icon;
            }
            icon = IconFactory.CreateTrayIcon(color);
            _trayIcons[key] = icon;
            return icon;
        }

        private void ShowEventLoop()
        {
            while (true)
            {
                try
                {
                    if (!_showEvent.WaitOne(500))
                    {
                        continue;
                    }
                    if (_exiting || IsDisposed)
                    {
                        break;
                    }
                    BeginInvoke(new MethodInvoker(ShowFromTray));
                }
                catch (InvalidOperationException)
                {
                    if (IsDisposed || _exiting)
                    {
                        break;
                    }
                    Thread.Sleep(100);
                }
                catch
                {
                    break;
                }
            }
        }

        private void ShowFromTray()
        {
            if (_exiting || IsDisposed)
            {
                return;
            }
            _allowVisible = true;
            ShowInTaskbar = true;
            if (!Visible)
            {
                Show();
            }
            if (WindowState == FormWindowState.Minimized)
            {
                WindowState = FormWindowState.Normal;
            }
            NativeMethods.SetForegroundWindow(Handle);
            Activate();
            BringToFront();
            RefreshUi();
        }

        private void HideToTray()
        {
            _allowVisible = false;
            Hide();
            ShowInTaskbar = false;
            if (!_hideHintShown)
            {
                _hideHintShown = true;
                try
                {
                    _tray.ShowBalloonTip(
                        1500,
                        "Zapret × VPN",
                        "Приложение свёрнуто в трей и продолжает работать.",
                        ToolTipIcon.Info);
                }
                catch
                {
                }
            }
        }

        private void SetAutoModeFromUi(bool enabled)
        {
            if (_monitor == null || _monitor.AutoMode == enabled)
            {
                return;
            }
            _monitor.SetAutoMode(enabled);
            if (_active != null) { if (enabled) _active.Set(); else _active.Reset(); }
            _settings.AutoMode = enabled;
            if (!_preview) _settings.Save();
            RefreshUi();
        }

        private void ToggleStartupFromMenu()
        {
            _startupSwitch.Checked = !_startupEnabled;
            ApplyStartupDesired(_startupSwitch.Checked);
        }

        private void ApplyStartupDesired(bool desired)
        {
            if (_preview || desired == _startupEnabled) return;
            string error;
            bool ok = desired
                ? StartupTask.Enable(out error)
                : StartupTask.Disable(out error);

            if (!ok)
            {
                AppLog.Write("Не удалось изменить автозапуск: " + error);
                _startupSwitch.Checked = _startupEnabled;
            }
            else
            {
                _startupEnabled = StartupTask.IsInstalled();
                _settings.StartWithWindows = _startupEnabled;
                if (_startupEnabled)
                {
                    _settings.TaskVersion = StartupTask.TaskSchemaVersion;
                }
                if (!_preview) _settings.Save();
                _startupSwitch.Checked = _startupEnabled;
                AppLog.Write(_startupEnabled ? "Автозапуск включён." : "Автозапуск выключен.");
            }
            RefreshUi();
        }

        private void OnPrimaryClick()
        {
            if (_monitor == null || _monitor.AutoMode)
            {
                return;
            }
            string status = _monitor.ServiceStatus;
            if (status == "Running")
            {
                _monitor.RequestStop();
            }
            else if (status == "Stopped")
            {
                _monitor.RequestStart();
            }
        }

        private void OnManualFromMenu()
        {
            OnPrimaryClick();
        }

        private void OpenLogFile()
        {
            try
            {
                if (!File.Exists(AppLog.FilePath))
                {
                    AppLog.Write("Журнал создан.");
                }
                Process.Start("notepad.exe", "\"" + AppLog.FilePath + "\"");
            }
            catch (Exception ex)
            {
                AppLog.Write("Не удалось открыть журнал: " + ex.Message);
            }
        }

        private void ExitApplication()
        {
            if (_exiting)
            {
                return;
            }
            _exiting = true;
            AppLog.Write("Выход из приложения.");
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_exiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                HideToTray();
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _exiting = true;
            if (_uiTimer != null)
            {
                _uiTimer.Stop();
                _uiTimer.Dispose();
                _uiTimer = null;
            }
            if (_monitor != null)
            {
                _monitor.Dispose();
                _monitor = null;
            }
            if (_active != null) { _active.Reset(); _active.Dispose(); }
            DisposeTrayResources();
            base.OnFormClosed(e);
        }

        private void DisposeTrayResources()
        {
            if (_tray != null)
            {
                _tray.Visible = false;
                _tray.Icon = null;
                _tray.Dispose();
                _tray = null;
            }
            foreach (Icon icon in _trayIcons.Values)
            {
                icon.Dispose();
            }
            _trayIcons.Clear();
            if (_menu != null)
            {
                _menu.Dispose();
                _menu = null;
            }
            if (_toolTip != null)
            {
                _toolTip.Dispose();
                _toolTip = null;
            }
        }

        private static void SetText(Label label, string text)
        {
            if (label != null && label.Text != text)
            {
                label.Text = text;
            }
        }

        private static void SetColor(Control control, Color color)
        {
            if (control != null && control.ForeColor != color)
            {
                control.ForeColor = color;
            }
        }

        private static void SetDot(Label dot, Color color)
        {
            SetColor(dot, color);
        }

        private void RefreshUi()
        {
            if (_monitor == null || IsDisposed || _tray == null)
            {
                return;
            }

            bool vpnKnown = _monitor.IsVpnKnown;
            bool vpnUp = _monitor.IsVpnUp;
            string status = _monitor.ServiceStatus;
            bool installed = _monitor.ServiceInstalled;
            bool auto = _monitor.AutoMode;
            string error = _monitor.LastError;

            _autoSwitch.Checked = auto;
            _startupSwitch.Checked = _startupEnabled;

            // VPN card
            if (!vpnKnown)
            {
                SetDot(_vpnDot, Palette.Dim);
                SetText(_vpnValue, "Проверка...");
                SetText(_vpnSub, "Проверка сетевых адаптеров");
            }
            else if (vpnUp)
            {
                SetDot(_vpnDot, Palette.Green);
                SetText(_vpnValue, "Подключён");
                SetText(_vpnSub, _monitor.Adapter);
            }
            else
            {
                SetDot(_vpnDot, Palette.Dim);
                SetText(_vpnValue, "Отключён");
                SetText(_vpnSub, "Нет активных туннелей");
            }

            // Zapret card
            Color zapretDot;
            string zapretValue;
            string zapretSub;
            if (!installed)
            {
                zapretDot = Palette.Red;
                zapretValue = "Не найдена";
                zapretSub = "Служба zapret не установлена";
            }
            else if (status == "Running")
            {
                zapretDot = Palette.Green;
                zapretValue = "Работает";
                zapretSub = auto ? "Автопереключение включено" : "Ручное управление";
            }
            else if (status == "Stopped")
            {
                zapretValue = "Остановлена";
                if (auto && vpnKnown && vpnUp)
                {
                    zapretDot = Palette.Blue;
                    zapretSub = "Пауза из-за активного VPN";
                }
                else
                {
                    zapretDot = Palette.Amber;
                    zapretSub = auto ? "Автопереключение включено" : "Ручное управление";
                }
            }
            else if (status == "StartPending")
            {
                zapretDot = Palette.Blue;
                zapretValue = "Запускается...";
                zapretSub = "Дождитесь завершения";
            }
            else if (status == "StopPending")
            {
                zapretDot = Palette.Blue;
                zapretValue = "Останавливается...";
                zapretSub = "Дождитесь завершения";
            }
            else if (status == "NotInstalled")
            {
                zapretDot = Palette.Red;
                zapretValue = "Не найдена";
                zapretSub = "Служба zapret не установлена";
            }
            else
            {
                zapretDot = Palette.Red;
                zapretValue = "Недоступна";
                zapretSub = "Не удалось получить состояние";
            }
            SetDot(_zapretDot, zapretDot);
            SetText(_zapretValue, zapretValue);
            SetText(_zapretSub, zapretSub);

            // Hint
            string hintText;
            Color hintColor;
            if (!installed)
            {
                hintText = "Служба zapret не найдена. Проверь установку zapret.";
                hintColor = Palette.Red;
            }
            else if (!string.IsNullOrEmpty(error))
            {
                hintText = "Ошибка управления службой zapret. Подробности в журнале.";
                hintColor = Palette.Red;
            }
            else if (auto && vpnKnown && vpnUp)
            {
                hintText = status == "Stopped" ? "VPN активен. После отключения последнего туннеля zapret запустится автоматически." : "VPN подключён. Ожидание остановки zapret…";
                hintColor = Palette.Muted;
            }
            else if (auto)
            {
                hintText = !vpnKnown ? "Проверяем состояние VPN…" : status == "Running" ? "При подключении VPN служба zapret остановится автоматически." : "VPN отключён. Ожидание запуска zapret…";
                hintColor = Palette.Muted;
            }
            else
            {
                hintText = "Автопереключение на паузе. Управляй службой zapret вручную кнопкой ниже.";
                hintColor = Palette.Amber;
            }
            if (auto && installed && error=="" && _monitor.AppMessage!="")
            {
                hintText = _monitor.AppMessage;
                hintColor = Palette.Accent;
            }
            if (_preview) hintText = "Предпросмотр. Управление службой и сохранение настроек отключены.";
            SetText(_hint, hintText);
            SetColor(_hint, hintColor);

            // Manual button
            string primaryText;
            bool primaryEnabled = false;
            bool danger = false;
            string tip = string.Empty;
            if (!installed)
            {
                primaryText = "Служба не найдена";
            }
            else if (status == "Running")
            {
                primaryText = "Остановить zapret";
                danger = true;
                primaryEnabled = !auto;
            }
            else if (status == "Stopped")
            {
                primaryText = "Запустить zapret";
                primaryEnabled = !auto;
            }
            else if (status == "StartPending")
            {
                primaryText = "Запускается...";
            }
            else if (status == "StopPending")
            {
                primaryText = "Останавливается...";
            }
            else
            {
                primaryText = "Служба недоступна";
            }

            if (auto && installed)
            {
                tip = "Выключи автоматическое переключение, чтобы управлять службой вручную.";
            }
            else if (status == "StartPending" || status == "StopPending")
            {
                tip = "Дождитесь завершения операции.";
            }
            else if (!installed)
            {
                tip = "Служба zapret не найдена.";
            }

            if (_btnPrimary.Text != primaryText)
            {
                _btnPrimary.Text = primaryText;
            }
            if (_btnPrimary.Enabled != primaryEnabled)
            {
                _btnPrimary.Enabled = primaryEnabled;
            }
            string styleKey = danger ? "danger" : "primary";
            if (_primaryStyleKey != styleKey)
            {
                ApplyPrimaryButtonStyle(danger);
                _primaryStyleKey = styleKey;
            }
            if (_toolTip != null && _lastPrimaryTip != tip)
            {
                _toolTip.SetToolTip(_btnPrimary, tip);
                _lastPrimaryTip = tip;
            }

            // Log preview
            int logVersion = AppLog.Version;
            if (logVersion != _lastLogVersion)
            {
                _lastLogVersion = logVersion;
                if (_logView != null)
                {
                    _logView.SetLines(AppLog.GetRecent());
                }
            }

            // Tray icon and tooltip
            string iconKey = "slate";
            if (!installed || status == "Unknown")
            {
                iconKey = "red";
            }
            else if (!auto)
            {
                iconKey = "amber";
            }
            else if (vpnKnown && vpnUp)
            {
                iconKey = "blue";
            }
            else if (status == "Running")
            {
                iconKey = "green";
            }
            else if (status == "Stopped")
            {
                iconKey = "amber";
            }
            else
            {
                iconKey = "blue";
            }
            if (_trayIconKey != iconKey)
            {
                _tray.Icon = GetTrayIcon(iconKey);
                _trayIconKey = iconKey;
            }

            string vpnText = !vpnKnown ? "проверка" : (vpnUp ? "подключён" : "отключён");
            string zapretText;
            if (!installed)
            {
                zapretText = "служба не найдена";
            }
            else if (status == "Running")
            {
                zapretText = "работает";
            }
            else if (status == "Stopped")
            {
                zapretText = "остановлена";
            }
            else if (status == "StartPending")
            {
                zapretText = "запускается";
            }
            else if (status == "StopPending")
            {
                zapretText = "останавливается";
            }
            else
            {
                zapretText = "недоступна";
            }
            string trayText = "Zapret × VPN — VPN: " + vpnText + ", Zapret: " + zapretText +
                (auto ? " (авто)" : " (вручную)");
            if (trayText.Length > 63)
            {
                trayText = trayText.Substring(0, 63);
            }
            if (_lastTrayText != trayText)
            {
                _tray.Text = trayText;
                _lastTrayText = trayText;
            }

            // Tray menu
            if (_menu != null)
            {
                _miVpn.Text = "VPN: " + vpnText;
                _miZapret.Text = "Zapret: " + zapretText;
                _miAuto.Checked = auto;
                bool manualAvailable = !auto && installed && (status == "Running" || status == "Stopped");
                _miManual.Enabled = manualAvailable;
                _miManual.Text = status == "Running" ? "Остановить zapret" : "Запустить zapret";
                _miStartup.Checked = _startupEnabled;
            }
        }
    }
}
