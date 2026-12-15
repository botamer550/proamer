using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ProTradingApp.Services;
using ProTradingApp.Services.Engine;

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
            Chart.NoteChanged += note => RangeNote.Text = note;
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
            VotesBasisText.Text = signal.VoteBasis;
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
            var weighted = signal.Analysts.Sum(a => a.Score * a.Weight);
            AnalystsHint.Text = $"{signal.Analysts.Count} وحدة · المجموع الموزون {(weighted >= 0 ? "+" : "")}{weighted.ToString("N1", CultureInfo.InvariantCulture)} (العتبة ±14)";
            LevelsBasisText.Text = signal.LevelsBasis;
            RenderChart(signal);

            FreshnessText.Text = $"آخر تحديث للتحليل {signal.GeneratedText} · المصدر: {(demo ? "محاكاة داخلية لمحرك التحليل" : string.IsNullOrEmpty(signal.DataSource) ? "الخادم المحلي" : signal.DataSource)}";
        }

        /// <summary>
        /// Draws the chart from the engine's own candle series and the same Indicators functions
        /// the gate uses, then prints the current values beside it.
        /// </summary>
        private void RenderChart(Signal signal)
        {
            try
            {
                var candles = SimulatedMarket.Candles(signal.Symbol, signal.Timeframe);
                var closes = candles.Select(c => c.Close).ToList();
                var ema20 = Indicators.Ema(closes, 20);
                var ema50 = Indicators.Ema(closes, 50);
                var ema200 = Indicators.Ema(closes, 200);
                var rsiSeries = Indicators.RsiSeries(candles);
                var (macdSeries, signalSeries) = Indicators.MacdSeries(candles);
                var adxSeries = Indicators.AdxSeries(candles).Select(a => a.Adx).ToList();
                var (swingHigh, swingLow) = Indicators.Swing(candles, 60);
                Chart.SetData(candles, ema20, ema50, ema200, rsiSeries, macdSeries, signalSeries, adxSeries,
                    swingHigh, swingLow, signal.EntryPrice, signal.StopLoss, signal.TakeProfit1);

                var inv = CultureInfo.InvariantCulture;
                var d = Math.Min(5, Position.DigitsFor(signal.Symbol));
                RsiVal.Text = rsiSeries[^1].ToString("N1", inv);
                MacdVal.Text = macdSeries[^1].ToString("N5", inv) + " / " + signalSeries[^1].ToString("N5", inv);
                var adxNow = Indicators.Adx(candles);
                AdxVal.Text = $"{adxNow.Adx:N1} (+DI {adxNow.PlusDi:N1} / -DI {adxNow.MinusDi:N1})";
                SwingHighVal.Text = swingHigh.ToString("N" + d, inv);
                SwingLowVal.Text = swingLow.ToString("N" + d, inv);
                ChartNote.Text =
                    "الشموع والمؤشرات مرسومة من نفس دوال المحرك اللي البوابة بتستخدمها، مفيش حساب تاني. " +
                    "الخطوط: أحمر متقطع = قمة الحركة (60 شمعة) · أخضر متقطع = قاع الحركة · أبيض = الدخول · أحمر غامق = وقف الخسارة · أخضر غامق = الهدف الأول.";
            }
            catch
            {
                ChartNote.Text = "مش قادر أرسم الشارت للزوج ده دلوقتي.";
            }
        }

        /// <summary>
        /// Shows only the signals that survived every rejection rule, strongest first, and keeps
        /// the rejected ones in their own list with the reason each one was filtered out.
        /// </summary>
        public void RenderScanner(List<FilteredSignal> filtered, bool demo)
        {
            var best = filtered.Where(f => f.Accepted).OrderByDescending(f => f.RankScore).ToList();
            var rejected = filtered.Where(f => !f.Accepted).OrderByDescending(f => f.Signal.Confidence).ToList();

            BestList.ItemsSource = best;
            RejectedList.ItemsSource = rejected;
            BestCount.Text = best.Count.ToString();
            RejectedCount.Text = rejected.Count.ToString();
            NoBest.Visibility = best.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            NoBest.TextWrapping = TextWrapping.Wrap;
            if (best.Count == 0)
            {
                var closest = rejected.OrderBy(f => f.FailedCount).ThenByDescending(f => f.Signal.Confidence).Take(3).ToList();
                NoBest.Text = closest.Count == 0
                    ? "مفيش إشارة عدّت كل القواعد في الدورة دي"
                    : "مفيش إشارة عدّت كل القواعد في الدورة دي. الأقرب:\n" +
                      string.Join("\n", closest.Select((c, i) => $"{i + 1}. {c.Symbol} {c.DirectionAr} — ناقصه {c.FailedRulesShort}"));
            }
            var rrs = filtered.Where(f => f.Signal.MeasuredRewardRisk > 0).Select(f => f.Signal.MeasuredRewardRisk).ToList();
            var rrText = rrs.Count == 0
                ? "مفيش قياس R:R متاح"
                : $"R:R المقاس من {rrs.Min():N2} إلى {rrs.Max():N2} والمطلوب {_gate:N1}";
            ScanCounters.Text = $"اتفحص {filtered.Count} · مقبولة {best.Count} · مرفوضة {rejected.Count} · {rrText}";

            FreshnessText.Text = $"ماسح الفرص · المصدر: {(demo ? "محاكاة داخلية لمحرك التحليل" : "الخادم المحلي")} · {DateTime.Now:HH:mm:ss}";
        }

        /// <summary>Opens the scanner sub-tab (used by the design harness and by deep links).</summary>
        public void ShowScanner()
        {
            TabScanner.IsChecked = true;
            _scanner = true;
            SinglePanel.Visibility = Visibility.Collapsed;
            ScannerPanel.Visibility = Visibility.Visible;
            ScannerRequested?.Invoke();
        }

        private double _gate = 2.0;
        public void SetGate(double gate) { _gate = gate; }

        public int DailyCap => int.TryParse(DailyCapBox.Text, out var v) && v > 0 ? v : 5;
    }
}
