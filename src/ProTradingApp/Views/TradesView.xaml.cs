using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using ProTradingApp.Services;

namespace ProTradingApp.Views
{
    public class TradeRow
    {
        public string Symbol { get; set; } = "";
        public string Timeframe { get; set; } = "";
        public string DirectionAr { get; set; } = "";
        public string DirectionColor { get; set; } = "#7C889C";
        public string VolumeText { get; set; } = "";
        public string EntryText { get; set; } = "";
        public string ExitText { get; set; } = "";
        public string PnlText { get; set; } = "";
        public string PnlColor { get; set; } = "#7C889C";
        public string PipsText { get; set; } = "";
        public string StateText { get; set; } = "";
        public string StateColor { get; set; } = "#7C889C";
        public string Note { get; set; } = "";
        public string TimeText { get; set; } = "";
    }

    public partial class TradesView : UserControl
    {
        private Snapshot _snapshot = new();
        private string _tab = "open";

        public TradesView()
        {
            InitializeComponent();
        }

        public void Render(Snapshot snap)
        {
            _snapshot = snap;
            Apply();
        }

        private void Tab_Click(object sender, RoutedEventArgs e)
        {
            _tab = TabOpen.IsChecked == true ? "open"
                 : TabWin.IsChecked == true ? "win"
                 : TabLoss.IsChecked == true ? "loss"
                 : "all";
            Apply();
        }

        private void Apply()
        {
            var rows = new List<TradeRow>();

            if (_tab == "open")
            {
                ExitHeader.Text = "الحالي";
                foreach (var p in _snapshot.Positions)
                    rows.Add(new TradeRow
                    {
                        Symbol = p.Symbol,
                        Timeframe = p.Timeframe,
                        DirectionAr = p.DirectionAr,
                        DirectionColor = p.DirectionColor,
                        VolumeText = p.Volume.ToString("N2", CultureInfo.InvariantCulture),
                        EntryText = p.EntryText,
                        ExitText = p.CurrentText,
                        PnlText = p.PnlText,
                        PnlColor = p.PnlColor,
                        PipsText = p.PnlPips.ToString("N1", CultureInfo.InvariantCulture) + " نقطة",
                        StateText = "مفتوحة",
                        StateColor = "#3B9EFF",
                        Note = p.Source == "BOT" ? "من البوت · ثقة " + Math.Round(p.Confidence) + "%" : "يدوي",
                        TimeText = p.OpenedText,
                    });
            }
            else
            {
                ExitHeader.Text = "الخروج";
                IEnumerable<ClosedTrade> src = _snapshot.History;
                if (_tab == "win") src = src.Where(t => t.PnlUsd > 0);
                else if (_tab == "loss") src = src.Where(t => t.PnlUsd < 0);

                foreach (var t in src)
                    rows.Add(new TradeRow
                    {
                        Symbol = t.Symbol,
                        Timeframe = t.Timeframe,
                        DirectionAr = t.DirectionAr,
                        DirectionColor = t.DirectionColor,
                        VolumeText = t.Volume.ToString("N2", CultureInfo.InvariantCulture),
                        EntryText = t.EntryText,
                        ExitText = t.ExitText,
                        PnlText = t.PnlText,
                        PnlColor = t.PnlColor,
                        PipsText = t.PnlPips.ToString("N1", CultureInfo.InvariantCulture) + " نقطة · " + t.DurationText,
                        StateText = "مقفولة " + t.StateAr,
                        StateColor = t.StateColor,
                        Note = string.IsNullOrEmpty(t.CloseReason) ? "" : t.CloseReason,
                        TimeText = t.ClosedText,
                    });
            }

            TradesList.ItemsSource = rows;
            EmptyText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            CountText.Text = rows.Count.ToString();
            var nets = rows.Select(r => ParsePnl(r.PnlText)).ToList();
            var net = nets.Sum();
            NetText.Text = (net >= 0 ? "+$" : "-$") + Math.Abs(net).ToString("N2", CultureInfo.InvariantCulture);
            NetText.Foreground = net >= 0 ? (System.Windows.Media.Brush)FindResource("EmeraldBrush") : (System.Windows.Media.Brush)FindResource("RedBrush");
            AvgText.Text = rows.Count == 0 ? "—" : (net / rows.Count).ToString("+$0.00;-$0.00", CultureInfo.InvariantCulture);
            BestWorstText.Text = rows.Count == 0 ? "—"
                : nets.Max().ToString("+$0.00;-$0.00", CultureInfo.InvariantCulture) + " / " + nets.Min().ToString("+$0.00;-$0.00", CultureInfo.InvariantCulture);
        }

        private static double ParsePnl(string text)
        {
            var cleaned = text.Replace("$", "").Replace("+", "").Replace(",", "").Trim();
            return double.TryParse(cleaned, NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 0;
        }
    }
}
