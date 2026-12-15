using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ProTradingApp.Services;

namespace ProTradingApp.Views
{
    public partial class AnalysisView : UserControl
    {
        private readonly string[] _symbols = { "XAUUSD", "EURUSD", "GBPUSD", "USDJPY", "USDCHF", "AUDUSD", "USDCAD", "EURJPY", "GBPJPY" };
        private readonly string[] _timeframes = { "M5", "M15", "H1", "H4" };
        private string _symbol = "XAUUSD";
        private string _timeframe = "H1";
        private bool _scanner;
        private readonly Dictionary<string, RadioButton> _symbolButtons = new();
        private readonly Dictionary<string, RadioButton> _timeframeButtons = new();

        public event Action<string, string>? SignalRequested;
        public event Action? ScannerRequested;

        public AnalysisView()
        {
            InitializeComponent();
            BuildChips();
        }

        private void BuildChips()
        {
            foreach (var s in _symbols)
            {
                var chip = new RadioButton
                {
                    Style = (Style)FindResource("Chip"),
                    GroupName = "Symbol",
                    Content = SymbolLabel(s),
                    IsChecked = s == _symbol,
                };
                chip.Checked += (_, _) => { _symbol = s; RequestSignal(); };
                _symbolButtons[s] = chip;
                SymbolChips.Children.Add(chip);
            }
            foreach (var tf in _timeframes)
            {
                var chip = new RadioButton
                {
                    Style = (Style)FindResource("Chip"),
                    GroupName = "Timeframe",
                    Content = tf,
                    IsChecked = tf == _timeframe,
                };
                chip.Checked += (_, _) => { _timeframe = tf; RequestSignal(); };
                _timeframeButtons[tf] = chip;
                TimeframeChips.Children.Add(chip);
            }
        }

        private static string SymbolLabel(string symbol) => symbol switch
        {
            "XAUUSD" => "الدهب XAU",
            "USDJPY" => "دولار/ين",
            "EURUSD" => "يورو/دولار",
            "GBPUSD" => "جنيه/دولار",
            "USDCHF" => "دولار/فرنك",
            "AUDUSD" => "أسترالي/دولار",
            "USDCAD" => "دولار/كندي",
            "EURJPY" => "يورو/ين",
            "GBPJPY" => "جنيه/ين",
            _ => symbol,
        };

        public string SelectedSymbol => _symbol;
        public string SelectedTimeframe => _timeframe;

        private void RequestSignal()
        {
            if (_scanner) { ScannerRequested?.Invoke(); return; }
            SignalRequested?.Invoke(_symbol, _timeframe);
        }

        private void SubTab_Click(object sender, RoutedEventArgs e)
        {
            _scanner = TabScanner.IsChecked == true;
            SinglePanel.Visibility = _scanner ? Visibility.Collapsed : Visibility.Visible;
            ScannerPanel.Visibility = _scanner ? Visibility.Visible : Visibility.Collapsed;
            if (_scanner) ScannerRequested?.Invoke();
            else RequestSignal();
        }

        private void Refresh_Click(object sender, RoutedEventArgs e) => RequestSignal();

        public void RenderSignal(Signal? signal, bool demo)
        {
            if (signal == null)
            {
                FreshnessText.Text = "تعذر قراءة التحليل من الخادم المحلي دلوقتي";
                return;
            }

            ConsensusSymbol.Text = SymbolLabel(signal.Symbol) + " · " + signal.Timeframe;
            ConsensusDir.Text = signal.DirectionAr;
            ConsensusDir.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(signal.DirectionColor));
            ScoreText.Text = (signal.CompositeScore >= 0 ? "+" : "") + signal.CompositeScore.ToString("N1", CultureInfo.InvariantCulture);
            ScoreText.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(signal.DirectionColor));

            var width = Math.Min(360, Math.Abs(signal.CompositeScore) / 100.0 * 360);
            ScoreBar.Width = width;
            ScoreBar.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(signal.DirectionColor));

            ConfidenceText.Text = signal.ConfidenceText;
            VotesText.Text = signal.VoteSummary;
            MtfText.Text = signal.MtfSummary;

            var d = Position.DigitsFor(signal.Symbol);
            EntryText.Text = signal.EntryPrice.ToString("N" + d, CultureInfo.InvariantCulture);
            SlText.Text = signal.StopLoss.ToString("N" + d, CultureInfo.InvariantCulture);
            Tp1Text.Text = signal.TakeProfit1.ToString("N" + d, CultureInfo.InvariantCulture);
            Tp2Text.Text = signal.TakeProfit2.ToString("N" + d, CultureInfo.InvariantCulture);
            Tp3Text.Text = signal.TakeProfit3.ToString("N" + d, CultureInfo.InvariantCulture);
            RrText.Text = signal.RrText;
            LotText.Text = signal.LotText + " لوت";
            SlPipsText.Text = signal.SlPips.ToString("N1", CultureInfo.InvariantCulture);

            AnalystsList.ItemsSource = signal.Analysts;
            AnalystsHint.Text = signal.Analysts.Count + " محلل · أوزان مختلفة";

            FreshnessText.Text = $"آخر تحديث للتحليل {signal.GeneratedText} · المصدر: {(demo ? "محاكاة داخلية لمحرك التحليل" : string.IsNullOrEmpty(signal.DataSource) ? "الخادم المحلي" : signal.DataSource)}";
        }

        public void RenderScanner(List<Signal> shortSignals, List<Signal> longSignals, bool demo)
        {
            ShortList.ItemsSource = shortSignals.Where(s => s.Direction != "NEUTRAL").Take(6).ToList();
            LongList.ItemsSource = longSignals.Where(s => s.Direction != "NEUTRAL").Take(6).ToList();
            FreshnessText.Text = $"ماسح الفرص · M5 و H1 · المصدر: {(demo ? "محاكاة داخلية لمحرك التحليل" : "الخادم المحلي")} · {DateTime.Now:HH:mm:ss}";
        }
    }
}
