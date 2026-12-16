using System;
using System.ServiceProcess;
using System.Threading;

namespace ZapretHappTray
{
    internal sealed class ZapretMonitor : IDisposable
    {
        private readonly string _serviceName;
        private readonly bool _readOnly;
        private readonly object _sync = new object();
        private readonly Thread _thread;
        private readonly AutoResetEvent _wake = new AutoResetEvent(false);

        private volatile bool _stop;
        private bool _autoMode;
        private bool _vpnKnown;
        private bool _vpnUp;
        private bool _vpnCandidate;
        private int _vpnHits;
        private string _vpnAdapter = string.Empty;
        private string _serviceStatus = "Unknown";
        private bool _serviceInstalled;
        private string _lastError = string.Empty;
        private int _manualCommand;
        private DateTime _backoffUntil = DateTime.MinValue;
        private string _lastLogMessage = string.Empty;
        private DateTime _lastLogAt = DateTime.MinValue;

        public ZapretMonitor(string serviceName, bool autoMode, bool readOnly)
        {
            _serviceName = serviceName;
            _autoMode = autoMode;
            _readOnly = readOnly;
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

        public string VpnAdapter
        {
            get
            {
                lock (_sync)
                {
                    return _vpnAdapter;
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
                    LogError("Ошибка мониторинга: " + ex.Message);
                }
                _wake.WaitOne(500);
            }
        }

        private void Tick()
        {
            VpnAdapterInfo adapter = VpnDetector.FindActive();
            bool vpnUp = adapter != null;
            UpdateVpnState(vpnUp, vpnUp ? adapter.Display : string.Empty);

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

            bool shouldRun;
            bool actionNeeded = false;
            bool automatic = false;

            lock (_sync)
            {
                if (DateTime.UtcNow < _backoffUntil)
                {
                    return;
                }
                if (status == "StartPending" || status == "StopPending")
                {
                    return;
                }
                if (status != "Running" && status != "Stopped")
                {
                    return;
                }

                if (_autoMode)
                {
                    bool wantRunning = !_vpnUp;
                    bool isRunning = (status == "Running");
                    if (wantRunning != isRunning)
                    {
                        shouldRun = wantRunning;
                        actionNeeded = true;
                        automatic = true;
                    }
                    else
                    {
                        shouldRun = wantRunning;
                        actionNeeded = false;
                    }
                }
                else
                {
                    if (_manualCommand == 0)
                    {
                        shouldRun = false;
                        actionNeeded = false;
                    }
                    else
                    {
                        int command = _manualCommand;
                        _manualCommand = 0;
                        shouldRun = command > 0;
                        bool isRunning = (status == "Running");
                        actionNeeded = (shouldRun != isRunning);
                    }
                }
            }

            if (!actionNeeded)
            {
                return;
            }

            if (_readOnly)
            {
                return;
            }

            PerformServiceAction(shouldRun, automatic);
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

        private void UpdateVpnState(bool vpnUp, string adapterName)
        {
            bool changed = false;
            bool current = false;
            string currentAdapter = string.Empty;
            lock (_sync)
            {
                if (!_vpnKnown)
                {
                    _vpnKnown = true;
                    _vpnUp = vpnUp;
                    _vpnCandidate = vpnUp;
                    _vpnHits = 0;
                    _vpnAdapter = vpnUp ? adapterName : string.Empty;
                    changed = true;
                    current = _vpnUp;
                    currentAdapter = _vpnAdapter;
                }
                else if (vpnUp == _vpnUp)
                {
                    _vpnCandidate = vpnUp;
                    _vpnHits = 0;
                    _vpnAdapter = vpnUp ? adapterName : string.Empty;
                }
                else if (vpnUp == _vpnCandidate)
                {
                    _vpnHits++;
                    if (_vpnHits >= 2)
                    {
                        _vpnUp = vpnUp;
                        _vpnCandidate = vpnUp;
                        _vpnHits = 0;
                        _vpnAdapter = vpnUp ? adapterName : string.Empty;
                        changed = true;
                        current = _vpnUp;
                        currentAdapter = _vpnAdapter;
                    }
                }
                else
                {
                    _vpnCandidate = vpnUp;
                    _vpnHits = 1;
                }
            }

            if (changed)
            {
                AppLog.Write(current
                    ? "VPN подключён: " + currentAdapter + "."
                    : "VPN отключён.");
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
