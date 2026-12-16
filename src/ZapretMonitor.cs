using System;
using System.Net.NetworkInformation;
using System.ServiceProcess;
using System.Threading;

namespace ZapretHappTray
{
    internal sealed class ZapretMonitor : IDisposable
    {
        private readonly AppAutomation _apps;
        public string AppMessage { get { return _apps==null ? "" : _apps.Message; } }
        private readonly string _serviceName;
        private readonly bool _readOnly;
        private readonly object _sync = new object();
        private readonly Thread _thread;
        private readonly AutoResetEvent _wake = new AutoResetEvent(false);

        private volatile bool _stop;
        private bool _autoMode;
        private bool _vpnKnown;
        private bool _vpnUp;
        private readonly StableState _stable = new StableState();
        private volatile Rules _rules;
        private string _adapter = "";
        public string Adapter { get { lock (_sync) return _adapter; } }
        public void Configure(Rules rules) { _rules = rules; _wake.Set(); }
        private string _serviceStatus = "Unknown";
        private bool _serviceInstalled;
        private string _lastError = string.Empty;
        private int _manualCommand;
        private DateTime _backoffUntil = DateTime.MinValue;
        private string _lastLogMessage = string.Empty;
        private DateTime _lastLogAt = DateTime.MinValue;

        public ZapretMonitor(string serviceName, bool autoMode, bool readOnly, Rules rules)
        {
            _rules = rules;
            _serviceName = serviceName;
            _autoMode = autoMode;
            _readOnly = readOnly;
            if (!readOnly) _apps=new AppAutomation();
            _thread = new Thread(MonitorLoop);
            _thread.IsBackground = true;
            _thread.Name = "ZapretHappMonitor";
            _thread.Start();
        }

        public bool AutoMode
        {
            get
            {
                lock (_sync)
                {
                    return _autoMode;
                }
            }
        }

        public bool IsVpnKnown
        {
            get
            {
                lock (_sync)
                {
                    return _vpnKnown;
                }
            }
        }

        public bool IsVpnUp
        {
            get
            {
                lock (_sync)
                {
                    return _vpnUp;
                }
            }
        }

        public string ServiceStatus
        {
            get
            {
                lock (_sync)
                {
                    return _serviceStatus;
                }
            }
        }

        public bool ServiceInstalled
        {
            get
            {
                lock (_sync)
                {
                    return _serviceInstalled;
                }
            }
        }

        public string LastError
        {
            get
            {
                lock (_sync)
                {
                    return _lastError;
                }
            }
        }

        public void SetAutoMode(bool enabled)
        {
            bool changed = false;
            lock (_sync)
            {
                if (_autoMode != enabled)
                {
                    _autoMode = enabled;
                    if (enabled)
                    {
                        _manualCommand = 0;
                    }
                    changed = true;
                }
            }
            if (changed)
            {
                AppLog.Write(enabled ? "Автопереключение включено." : "Автопереключение поставлено на паузу.");
                _wake.Set();
            }
        }

        public void RequestStart()
        {
            lock (_sync)
            {
                if (_autoMode)
                {
                    return;
                }
                _manualCommand = 1;
            }
            _wake.Set();
        }

        public void RequestStop()
        {
            lock (_sync)
            {
                if (_autoMode)
                {
                    return;
                }
                _manualCommand = -1;
            }
            _wake.Set();
        }

        private void MonitorLoop()
        {
            while (!_stop)
            {
                try
                {
                    Tick();
                }
                catch (Exception ex)
                {
                    lock (_sync) { _vpnKnown = false; }
                    LogError("Ошибка мониторинга: " + ex.Message);
                }
                if (!_stop) _wake.WaitOne(500);
            }
            if (_apps!=null) _apps.Dispose();
        }

        private void Tick()
        {
            string detected = Detector.Detect(_rules);
            bool changed = _stable.Update(detected);
            lock (_sync)
            {
                _vpnKnown = _stable.Ready;
                if (changed)
                {
                    _adapter = detected;
                    _vpnUp = detected.Length > 0;
                    AppLog.Write(_vpnUp ? "VPN подключён · " + detected : "VPN отключён.");
                }
            }

            if (_apps!=null)
            {
                try
                {
                    if (!AutoMode) _apps.Reset();
                    else if (_stable.Ready && !_stop) _apps.Tick(_rules, detected.Length>0);
                }
                catch(Exception ex) { LogError("Ошибка правила приложения: "+ex.Message); }
            }

            bool installed;
            string status;
            try
            {
                using (ServiceController controller = new ServiceController(_serviceName))
                {
                    controller.Refresh();
                    status = controller.Status.ToString();
                    installed = true;
                }
            }
            catch (InvalidOperationException)
            {
                status = "NotInstalled";
                installed = false;
            }
            catch (Exception ex)
            {
                status = "Unknown";
                installed = false;
                LogError("Не удалось получить состояние службы zapret: " + ex.Message);
            }

            lock (_sync)
            {
                _serviceStatus = status;
                _serviceInstalled = installed;
            }

            if (!installed)
            {
                LogError("Служба zapret не найдена.");
                return;
            }

            bool automatic;
            int command;
            lock (_sync)
            {
                if (DateTime.UtcNow < _backoffUntil || (status != "Running" && status != "Stopped")) return;
                automatic = _autoMode;
                command = Decide(automatic, _vpnKnown, _vpnUp, status, _manualCommand);
                _manualCommand = 0;
                if (command == 0 && (!automatic || _vpnKnown)) _lastError = string.Empty;
            }
            if (command != 0 && !_readOnly && !_stop)
                PerformServiceAction(command > 0, automatic);
        }

        // 1 starts zapret, -1 stops it. Never start during an unconfirmed disconnect.
        internal static int Decide(bool auto, bool known, bool vpn, string service, int manual)
        {
            if (service != "Running" && service != "Stopped") return 0;
            int wanted = auto ? (!known ? 0 : vpn ? -1 : 1) : manual;
            if ((wanted > 0 && service == "Running") || (wanted < 0 && service == "Stopped")) return 0;
            return wanted;
        }

        private void PerformServiceAction(bool shouldRun, bool automatic)
        {
            string reason;
            if (automatic)
            {
                reason = shouldRun ? "VPN отключён — запуск службы zapret." : "VPN подключён — остановка службы zapret.";
            }
            else
            {
                reason = shouldRun ? "Запуск службы zapret вручную." : "Остановка службы zapret вручную.";
            }
            AppLog.Write(reason);

            try
            {
                using (ServiceController controller = new ServiceController(_serviceName))
                {
                    controller.Refresh();
                    if (shouldRun)
                    {
                        if (controller.Status == ServiceControllerStatus.StopPending)
                        {
                            controller.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(15));
                        }
                        if (controller.Status != ServiceControllerStatus.Running)
                        {
                            controller.Start();
                            controller.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(20));
                        }
                        AppLog.Write("Служба zapret запущена.");
                    }
                    else
                    {
                        if (controller.Status == ServiceControllerStatus.StartPending)
                        {
                            controller.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(15));
                        }
                        if (controller.Status != ServiceControllerStatus.Stopped)
                        {
                            controller.Stop();
                            controller.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(20));
                        }
                        AppLog.Write("Служба zapret остановлена.");
                    }
                    controller.Refresh();
                    lock (_sync)
                    {
                        _serviceStatus = controller.Status.ToString();
                        _lastError = string.Empty;
                        _backoffUntil = DateTime.MinValue;
                    }
                }
            }
            catch (Exception ex)
            {
                lock (_sync)
                {
                    _lastError = ex.Message;
                    _backoffUntil = DateTime.UtcNow.AddSeconds(5);
                }
                AppLog.Write("Ошибка управления службой zapret: " + ex.Message);
            }
        }

        private void LogError(string message)
        {
            lock (_sync)
            {
                if (_lastLogMessage == message &&
                    (DateTime.UtcNow - _lastLogAt).TotalSeconds < 60)
                {
                    return;
                }
                _lastLogMessage = message;
                _lastLogAt = DateTime.UtcNow;
            }
            AppLog.Write(message);
        }

        public void Dispose()
        {
            if (_stop)
            {
                return;
            }
            _stop = true;
            try
            {
                _wake.Set();
                _thread.Join(3000);
            }
            catch
            {
            }
            _wake.Dispose();
        }
    }
}
