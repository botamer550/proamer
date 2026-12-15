using System;
using System.Globalization;
using System.Linq;
using System.Windows.Controls;
using ProTradingApp.Services;

namespace ProTradingApp.Views
{
    public partial class DashboardView : UserControl
    {
        public DashboardView()
        {
            InitializeComponent();
        }

        public void Render(Snapshot snap)
        {
            var acc = snap.Account;
            BalanceText.Text = "$" + acc.Balance.ToString("N2", CultureInfo.InvariantCulture);
            EquityText.Text = "Equity $" + acc.Equity.ToString("N2", CultureInfo.InvariantCulture);
            FloatingText.Text = (acc.FloatingPnl >= 0 ? "+$" : "-$") + Math.Abs(acc.FloatingPnl).ToString("N2", CultureInfo.InvariantCulture);
            FloatingText.Foreground = acc.FloatingPnl >= 0
                ? (System.Windows.Media.Brush)FindResource("EmeraldBrush")
                : (System.Windows.Media.Brush)FindResource("RedBrush");
            MarginText.Text = $"هامش مستخدم ${acc.MarginUsed:N2} · رافعة 1:{acc.Leverage:N0}";

            OpenCountText.Text = snap.Positions.Count.ToString();
            var floating = snap.Positions.Sum(p => p.PnlUsd);
            OpenDetailText.Text = snap.Positions.Count == 0
                ? "لا يوجد تعرض حالي"
                : $"عائم {floating:+$0.00;-$0.00} · {snap.Positions.Count(p => p.PnlUsd >= 0)} رابحة";

            WinRateText.Text = acc.WinRate.ToString("N0") + "%";
            WinLossText.Text = $"{acc.WinningTrades} ربح · {acc.LosingTrades} خسارة من {acc.TotalTrades}";

            SubtitleText.Text = $"آخر تحديث {snap.UpdatedAt:HH:mm:ss} · {(snap.Demo ? "بيانات محاكاة داخلية — مفيش حساب مربوط" : "مصدر البيانات: الخادم المحلي")}";
            ModeBadge.Text = snap.Demo ? "محاكاة" : acc.Mode == "PAPER" ? "حساب ديمو (Paper)" : acc.Mode;
            PositionsHint.Text = $"{snap.Positions.Count} صفقة";

            PositionsList.ItemsSource = snap.Positions;
            NoPositions.Visibility = snap.Positions.Count == 0 ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
            ClosedList.ItemsSource = snap.History.Take(5).ToList();
        }

        public void RenderSignals(System.Collections.Generic.List<Signal> signals)
        {
            SignalsList.ItemsSource = signals
                .Where(s => s.Direction != "NEUTRAL")
                .OrderByDescending(s => Math.Abs(s.CompositeScore))
                .Take(4)
                .ToList();
        }
    }
}
