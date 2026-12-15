using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using ProTradingApp.Services;

namespace ProTradingApp
{
    public partial class App : Application
    {
        public ServerManager? ServerManager { get; private set; }
        public ApiClient Api { get; private set; }
        public SettingsStore SettingsStore { get; private set; }
        public NotificationService Notifications { get; private set; }
        public TradeMonitor Monitor { get; private set; }

        /// <summary>
        /// Demo/design mode: the shell runs with sample data and does NOT start or touch the
        /// embedded trading server. Used to build and inspect the interface safely.
        /// </summary>
        public bool DemoMode { get; private set; }

        public string InitialPage { get; private set; } = "dashboard";

        private DispatcherTimer _healthCheckTimer;
        private bool _isShuttingDown = false;

        private async void Application_Startup(object sender, StartupEventArgs e)
        {
            DispatcherUnhandledException += (s, args) =>
            {
                LogError("UI Thread Exception", args.Exception);
                args.Handled = true;
            };
            AppDomain.CurrentDomain.UnhandledException += (s, args) =>
            {
                LogError("AppDomain Exception", args.ExceptionObject as Exception);
            };
            TaskScheduler.UnobservedTaskException += (s, args) =>
            {
                LogError("Task Exception", args.Exception);
                args.SetObserved();
            };

            DemoMode = e.Args.Any(a => a.Equals("--design-preview", StringComparison.OrdinalIgnoreCase))
                       || Environment.GetEnvironmentVariable("PROAMER_DEMO") == "1";
#if SIMULATION_ONLY
            // Simulation-only package: there is no embedded server in this build at all,
            // so it always runs on internal simulation data.
            DemoMode = true;
#endif
            var page = Environment.GetEnvironmentVariable("PROAMER_PAGE");
            if (!string.IsNullOrWhiteSpace(page)) InitialPage = page.Trim().ToLowerInvariant();

            SettingsStore = new SettingsStore();
            Notifications = new NotificationService(SettingsStore) { DryRun = true };
#if SIMULATION_ONLY
            Api = new ApiClient(() => 0);
            Monitor = new TradeMonitor(Api, demo: true);
#else
            ServerManager = new ServerManager(() => SettingsStore.Settings);
            Api = new ApiClient(() => ServerManager.Port);
            Monitor = new TradeMonitor(Api, DemoMode);
#endif

            if (DemoMode)
            {
                Monitor.Start();
                return;
            }
#if !SIMULATION_ONLY

            _instanceMutex = new Mutex(true, @"Local\ProTradingAppSingleInstance", out bool isFirstInstance);
            if (!isFirstInstance)
            {
                MessageBox.Show(
                    "البرنامج يعمل بالفعل. انظر أيقونته في شريط النظام.",
                    "Proamer #ABO3AMER",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                Shutdown();
                return;
            }

            var splash = new SplashWindow();
            splash.Show();

            try
            {
                var progress = new Progress<(string Message, int Percent)>(p => splash.UpdateProgress(p.Message, p.Percent));
                await ServerManager.StartAsync(progress);
                await WaitForServerHealthyAsync();
                splash.Close();
            }
            catch (Exception ex)
            {
                splash.Close();
                LogError("Server startup failed", ex);
                MessageBox.Show($"فشل تشغيل الخادم المدمج:\n{ex.Message}", "Proamer #ABO3AMER - خطأ",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                ServerManager?.Dispose();
                Shutdown();
                return;
            }

            Monitor.Start();
            _healthCheckTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
            _healthCheckTimer.Tick += async (s, args) => await CheckServerHealthAsync();
            _healthCheckTimer.Start();
#endif
        }

        private Mutex _instanceMutex;

        private async Task WaitForServerHealthyAsync(int maxAttempts = 60)
        {
            for (int i = 0; i < maxAttempts; i++)
            {
                if (ServerManager?.IsHealthy == true) return;
                await Task.Delay(500);
            }
            throw new TimeoutException("Server failed to become healthy within timeout");
        }

        private async Task CheckServerHealthAsync()
        {
            if (_isShuttingDown) return;
            try
            {
                if (ServerManager != null && !ServerManager.IsHealthy) await ServerManager.RestartAsync();
            }
            catch (Exception ex)
            {
                LogError("Health check failed", ex);
            }
        }

        private void Application_Exit(object sender, ExitEventArgs e)
        {
            _isShuttingDown = true;
            _healthCheckTimer?.Stop();
            Monitor?.Stop();
            ServerManager?.Dispose();
            try { _instanceMutex?.ReleaseMutex(); } catch { }
            _instanceMutex?.Dispose();
        }

        private void LogError(string context, Exception ex)
        {
            if (ex == null) return;
            try
            {
                var logPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Proamer", "logs", $"error_{DateTime.Now:yyyyMMdd}.log");
                Directory.CreateDirectory(Path.GetDirectoryName(logPath));
                File.AppendAllText(logPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {context}: {ex}\n\n");
            }
            catch { }
        }
    }
}
