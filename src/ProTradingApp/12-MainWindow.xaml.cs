using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Hardcodet.Wpf.TaskbarNotification;
using Microsoft.Web.WebView2.Core;
using ProTradingApp.Services;
using ProTradingApp.Views;

namespace ProTradingApp
{
    public partial class MainWindow : Window
    {
        private readonly App _app;
        private readonly ServerManager? _serverManager;
        private readonly TradeMonitor _monitor;
        private readonly NotificationService _notifications;
        private readonly SignalFilterEngine _filter = new();

        private DashboardView _dashboard;
        private TradesView _trades;
        private AnalysisView _analysis;
        private AccountsView _accounts;
        private AlertsView _alerts;

        private TaskbarIcon _trayIcon;
        private bool _isDragging;
        private Point _dragStart;
        private WindowState _previousState = WindowState.Normal;
        private bool _isShuttingDown;
        private bool _webViewReady;
        private bool _webViewInitializing;
        private readonly DispatcherTimer _toastTimer = new() { Interval = TimeSpan.FromSeconds(7) };
        private string _currentPage = "dashboard";

        public MainWindow()
        {
            InitializeComponent();
            _app = (App)Application.Current;
            _serverManager = _app.ServerManager;
            _monitor = _app.Monitor;
            _notifications = _app.Notifications;

            _dashboard = new DashboardView();
            _trades = new TradesView();
            _analysis = new AnalysisView();
            _accounts = new AccountsView(_app.SettingsStore);
            _alerts = new AlertsView(_app.SettingsStore, _notifications);

            DashboardHost.Children.Add(_dashboard);
            TradesHost.Children.Add(_trades);
            AnalysisHost.Children.Add(_analysis);
            AccountsHost.Children.Add(_accounts);
            AlertsHost.Children.Add(_alerts);

            _analysis.SignalRequested += async (symbol, tf) => await LoadSignalAsync(symbol, tf);
            _analysis.ScannerRequested += async () => await LoadScannerAsync();
            _accounts.RestartServerRequested += async () => await RestartServerAsync();

            _monitor.Updated += snap => Dispatcher.Invoke(() => OnSnapshot(snap));
            _monitor.TradeOpened += ev => Dispatcher.Invoke(() => OnTradeOpened(ev));
            _monitor.TradeClosed += ev => Dispatcher.Invoke(() => OnTradeClosed(ev));

            _toastTimer.Tick += (_, _) => { Toast.Visibility = Visibility.Collapsed; _toastTimer.Stop(); };

            if (_app.DemoMode) DemoBadge.Visibility = Visibility.Visible;
            TerminalNote.Text = _app.DemoMode
                ? "وضع التصميم: الخادم المدمج مش مشغّل، فمنصة التداول مش هتظهر هنا."
                : "منصة التداول الأصلية بتظهر هنا جوه البرنامج.";

            if (!_app.DemoMode) SetupTray();
            KeyDown += MainWindow_KeyDown;
            Loaded += (_, _) => ShowPage(_app.InitialPage);
        }

        // ================= tray =================
        private void SetupTray()
        {
            _trayIcon = new TaskbarIcon { ToolTipText = "Proamer #ABO3AMER", Visibility = Visibility.Visible };
            LoadTrayIcon();
            _trayIcon.TrayMouseDoubleClick += (_, _) => ShowWindow();
            _trayIcon.TrayLeftMouseUp += (_, _) => ShowWindow();

            var menu = new ContextMenu();
            menu.Items.Add(new MenuItem { Header = "إظهار النافذة", Command = new RelayCommand(_ => ShowWindow()) });
            menu.Items.Add(new MenuItem { Header = "إخفاء للنظام", Command = new RelayCommand(_ => HideToTray()) });
            menu.Items.Add(new Separator());
            menu.Items.Add(new MenuItem { Header = "إعادة تشغيل الخادم", Command = new RelayCommand(async _ => await RestartServerAsync()) });
            menu.Items.Add(new Separator());
            menu.Items.Add(new MenuItem { Header = "خروج", Command = new RelayCommand(_ => ExitApplication()) });
            _trayIcon.ContextMenu = menu;
        }

        private void LoadTrayIcon()
        {
            try
            {
                ImageSource? iconSource = null;
                var iconPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "icon.ico");
                if (File.Exists(iconPath))
                {
                    iconSource = new BitmapImage(new Uri(iconPath, UriKind.Absolute));
                }
                else
                {
                    var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("ProTradingApp.Assets.icon.ico");
                    if (stream != null)
                    {
                        using var icon = new System.Drawing.Icon(stream);
                        iconSource = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    }
                }
                if (iconSource == null) iconSource = Icon;
                if (iconSource != null)
                {
                    iconSource.Freeze();
                    _trayIcon.IconSource = iconSource;
                }
            }
            catch
            {
                var visual = new DrawingVisual();
                using (var dc = visual.RenderOpen())
                    dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(8, 153, 129)), null, new Rect(0, 0, 16, 16));
                var bmp = new RenderTargetBitmap(16, 16, 96, 96, PixelFormats.Pbgra32);
                bmp.Render(visual);
                bmp.Freeze();
                _trayIcon.IconSource = bmp;
            }
        }

        // ================= pages =================
        private void Nav_Click(object sender, RoutedEventArgs e)
        {
            if (NavTrades.IsChecked == true) ShowPage("trades");
            else if (NavAnalysis.IsChecked == true) ShowPage("analysis");
            else if (NavAccounts.IsChecked == true) ShowPage("accounts");
            else if (NavAlerts.IsChecked == true) ShowPage("alerts");
            else if (NavTerminal.IsChecked == true) ShowPage("terminal");
            else ShowPage("dashboard");
        }

        private void ShowPage(string page)
        {
            _currentPage = page;
            DashboardHost.Visibility = page == "dashboard" ? Visibility.Visible : Visibility.Collapsed;
            TradesHost.Visibility = page == "trades" ? Visibility.Visible : Visibility.Collapsed;
            AnalysisHost.Visibility = page == "analysis" ? Visibility.Visible : Visibility.Collapsed;
            AccountsHost.Visibility = page == "accounts" ? Visibility.Visible : Visibility.Collapsed;
            AlertsHost.Visibility = page == "alerts" ? Visibility.Visible : Visibility.Collapsed;
            TerminalHost.Visibility = page == "terminal" ? Visibility.Visible : Visibility.Collapsed;

            NavDashboard.IsChecked = page == "dashboard";
            NavTrades.IsChecked = page == "trades";
            NavAnalysis.IsChecked = page == "analysis";
            NavAccounts.IsChecked = page == "accounts";
            NavAlerts.IsChecked = page == "alerts";
            NavTerminal.IsChecked = page == "terminal";

            if (page == "analysis")
            {
                if (Environment.GetEnvironmentVariable("PROAMER_SCANNER") == "1") _analysis.ShowScanner();
                else _ = LoadSignalAsync(_analysis.SelectedSymbol, _analysis.SelectedTimeframe);
            }
            if (page == "alerts") _alerts.RefreshLog();
            if (page == "terminal") _ = EnsureWebViewAsync();
        }

        // ================= data =================
        private void OnSnapshot(Snapshot snap)
        {
            StatusDot.Fill = snap.Health.Reachable
                ? new SolidColorBrush(Color.FromRgb(0x12, 0xB8, 0x86))
                : new SolidColorBrush(Color.FromRgb(0xF0, 0x42, 0x4F));
            StatusLabel.Text = snap.Health.Reachable
                ? (snap.Demo ? "محاكاة" : (snap.Account.Mode == "PAPER" ? "ديمو · متصل" : snap.Account.Mode))
                : "الخادم متوقف";

            TickerList.ItemsSource = snap.Quotes.Take(5).Select(q => new
            {
                q.Symbol,
                PriceText = q.Mid.ToString("N" + Math.Min(5, q.Digits), System.Globalization.CultureInfo.InvariantCulture),
                ChangeText = (q.ChangePct >= 0 ? "+" : "") + q.ChangePct.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "%",
                ChangeColor = q.ChangePct >= 0 ? "#12B886" : "#F0424F",
            }).ToList();

            _dashboard.Render(snap);
            _trades.Render(snap);

            if (_currentPage == "dashboard")
            {
                var tf = _analysis.SelectedTimeframe;
                _ = _monitor.ScanAsync("H1").ContinueWith(t =>
                {
                    if (t.IsCompletedSuccessfully)
                        Dispatcher.Invoke(() => _dashboard.RenderSignals(t.Result));
                });
            }
        }

        private async Task LoadSignalAsync(string symbol, string timeframe)
        {
            try
            {
                var signal = await _monitor.GetSignalAsync(symbol, timeframe);
                _analysis.RenderSignal(signal, _app.DemoMode);
            }
            catch
            {
                _analysis.RenderSignal(null, _app.DemoMode);
            }
        }

        private async Task LoadScannerAsync()
        {
            try
            {
                _filter.Settings.MaxTradesPerDay = _analysis.DailyCap;
                _filter.Settings.MinRewardRisk = _app.SettingsStore.Settings.MinRewardRisk;
                _analysis.SetGate(_app.SettingsStore.Settings.MinRewardRisk);
                var signals = await _monitor.ScanAsync("H1");
                var now = DateTime.Now;
                var filtered = signals
                    .Where(s => s.Direction != "NEUTRAL")
                    .Select(s => _filter.Evaluate(s, now))
                    .ToList();
                _analysis.RenderScanner(filtered, _app.DemoMode);
            }
            catch
            {
                _analysis.RenderScanner(new List<FilteredSignal>(), _app.DemoMode);
            }
        }

        private async Task RestartServerAsync()
        {
            if (_app.DemoMode)
            {
                ShowToast("وضع التصميم", "إعادة تشغيل الخادم متاحة في النسخة العادية بس.");
                return;
            }
            if (_serverManager == null)
            {
                ShowToast("النسخة دي محاكاة", "مفيش خادم مربوط في النسخة دي.");
                return;
            }
            ShowToast("الخادم", "جاري إعادة التشغيل بالرافعة المحفوظة...");
            await _serverManager.RestartAsync();
        }

        private void OnTradeOpened(TradeEvent ev)
        {
            if (ev.Position == null) return;
            ShowToast("صفقة جديدة اتفتحت", $"{ev.Position.Symbol} · {ev.Position.DirectionAr} · {ev.Position.Volume:0.00} لوت");
            if (_notifications.Enabled && _notifications.Enabled)
                _ = _notifications.SendTradeOpenedAsync(ev.Position).ContinueWith(t =>
                {
                    if (t.IsCompletedSuccessfully) Dispatcher.Invoke(() => _alerts.Notify(t.Result.Summary));
                });
        }

        private void OnTradeClosed(TradeEvent ev)
        {
            var t = ev.Trade;
            var title = t.State == TradeState.ClosedWin ? "صفقة اتقفلت بمكسب" : t.State == TradeState.ClosedLoss ? "صفقة اتقفلت بخسارة" : "صفقة اتقفلت";
            ShowToast(title, $"{t.Symbol} · {t.DirectionAr} · {t.PnlText}");
            if (!_app.DemoMode)
                _trayIcon?.ShowBalloonTip(title, $"{t.Symbol} {t.PnlText}", t.State == TradeState.ClosedLoss ? BalloonIcon.Warning : BalloonIcon.Info);

            if (_notifications.Enabled)
                _ = _notifications.SendTradeClosedAsync(t).ContinueWith(r =>
                {
                    if (r.IsCompletedSuccessfully) Dispatcher.Invoke(() => _alerts.Notify(r.Result.Summary));
                });
        }

        private void ShowToast(string title, string body)
        {
            ToastTitle.Text = title;
            ToastBody.Text = body;
            Toast.BorderBrush = title.Contains("خسارة")
                ? new SolidColorBrush(Color.FromRgb(0xF0, 0x42, 0x4F))
                : new SolidColorBrush(Color.FromRgb(0x12, 0xB8, 0x86));
            Toast.Visibility = Visibility.Visible;
            _toastTimer.Stop();
            _toastTimer.Start();
        }

        // ================= webview =================
        private async Task EnsureWebViewAsync()
        {
            if (_app.DemoMode || _webViewReady || _webViewInitializing) return;
            _webViewInitializing = true;
            LoadingOverlay.Visibility = Visibility.Visible;
            try
            {
                var userData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Proamer", "WebView2");
                Directory.CreateDirectory(userData);
                var env = await CoreWebView2Environment.CreateAsync(null, userData, new CoreWebView2EnvironmentOptions
                {
                    AllowSingleSignOnUsingOSPrimaryAccount = false,
                    ExclusiveUserDataFolderAccess = true,
                });

                var webView = new Microsoft.Web.WebView2.Wpf.WebView2();
                WebViewContainer.Children.Insert(0, webView);
                await webView.EnsureCoreWebView2Async(env);

                var settings = webView.CoreWebView2.Settings;
                settings.AreDefaultContextMenusEnabled = false;
                settings.AreDevToolsEnabled = false;
                settings.IsStatusBarEnabled = false;
                settings.IsZoomControlEnabled = false;
                settings.IsBuiltInErrorPageEnabled = false;

                webView.CoreWebView2.NewWindowRequested += (_, e) => { e.Handled = true; webView.CoreWebView2.Navigate(e.Uri); };
                webView.NavigationCompleted += (_, e) =>
                {
                    LoadingOverlay.Visibility = Visibility.Collapsed;
                    if (!e.IsSuccess) ShowTerminalError("فشل التحميل: " + e.WebErrorStatus);
                };

                for (int i = 0; i < 40 && _serverManager?.IsHealthy != true; i++) await Task.Delay(250);
                if (_serverManager == null) { ShowTerminalError("مفيش خادم مربوط في النسخة دي."); return; }
                webView.CoreWebView2.Navigate(_serverManager.BaseUrl);
                TerminalPlaceholder.Visibility = Visibility.Collapsed;
                _webViewReady = true;
            }
            catch (Exception ex)
            {
                ShowTerminalError("WebView2 مش متاح: " + ex.Message);
            }
            finally
            {
                _webViewInitializing = false;
                LoadingOverlay.Visibility = Visibility.Collapsed;
            }
        }

        private void ShowTerminalError(string message)
        {
            LoadingOverlay.Visibility = Visibility.Collapsed;
            ErrorOverlay.Visibility = Visibility.Visible;
            ErrorText.Text = message;
        }

        private void BtnRetry_Click(object sender, RoutedEventArgs e)
        {
            ErrorOverlay.Visibility = Visibility.Collapsed;
            _webViewReady = false;
            _ = EnsureWebViewAsync();
        }

        // ================= chrome =================
        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            if (_monitor.Latest.Quotes.Count > 0) OnSnapshot(_monitor.Latest);
            _ = _monitor.PollAsync();
        }

        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2) { ToggleMaximize(); return; }
            _isDragging = true;
            _dragStart = e.GetPosition(this);
            if (e.OriginalSource is not Button) CaptureMouse();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_isDragging) return;
            var diff = e.GetPosition(this) - _dragStart;
            if (Math.Abs(diff.X) < 4 && Math.Abs(diff.Y) < 4) return;
            if (WindowState == WindowState.Maximized)
            {
                var mousePos = PointToScreen(e.GetPosition(this));
                WindowState = WindowState.Normal;
                Left = mousePos.X - RestoreBounds.Width * 0.5;
                Top = mousePos.Y - 24;
                _dragStart = new Point(RestoreBounds.Width * 0.5, 24);
            }
            Left += diff.X;
            Top += diff.Y;
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            if (_isDragging) { _isDragging = false; ReleaseMouseCapture(); }
        }

        private void BtnTray_Click(object sender, RoutedEventArgs e) => HideToTray();

        private void BtnMax_Click(object sender, RoutedEventArgs e) => ToggleMaximize();

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show(
                "تقليل البرنامج لشريط النظام أم الخروج تمامًا؟",
                "Proamer #ABO3AMER",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Question,
                MessageBoxResult.Yes);
            if (result == MessageBoxResult.Yes) HideToTray();
            else if (result == MessageBoxResult.No) ExitApplication();
        }

        private void ToggleMaximize()
        {
            if (WindowState == WindowState.Maximized)
            {
                WindowState = WindowState.Normal;
                MaxGlyph.Margin = new Thickness(0);
            }
            else
            {
                WindowState = WindowState.Maximized;
                MaxGlyph.Margin = new Thickness(0, 2, 2, 0);
            }
        }

        private void HideToTray()
        {
            Hide();
            if (!_app.DemoMode)
                _trayIcon?.ShowBalloonTip("Proamer #ABO3AMER", "البرنامج شغال في الخلفية. اضغط الأيقونة لإظهاره.", BalloonIcon.Info);
        }

        private void ShowWindow()
        {
            Show();
            WindowState = _previousState == WindowState.Minimized ? WindowState.Normal : _previousState;
            Activate();
        }

        private void ExitApplication()
        {
            _isShuttingDown = true;
            Application.Current.Shutdown();
        }

        private void Window_StateChanged(object sender, EventArgs e)
        {
            if (WindowState != WindowState.Minimized) _previousState = WindowState;
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (_isShuttingDown) return;
            e.Cancel = true;
            HideToTray();
        }

        private void MainWindow_KeyDown(object sender, KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.Escape:
                    HideToTray();
                    e.Handled = true;
                    break;
                case Key.F11:
                    ToggleMaximize();
                    e.Handled = true;
                    break;
                case Key.F5 when _currentPage == "terminal" && _webViewReady:
                    _ = EnsureWebViewAsync();
                    e.Handled = true;
                    break;
            }
        }
    }

    public class RelayCommand : ICommand
    {
        private readonly Action<object?> _execute;

        public RelayCommand(Action<object?> execute) => _execute = execute;

        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => _execute(parameter);
        public event EventHandler? CanExecuteChanged { add { } remove { } }
    }
}
