using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using ProTradingApp.Services.Engine;

namespace ProTradingApp.Views
{
    /// <summary>
    /// Candlestick chart with the engine's own overlays. Every series drawn here comes from the
    /// same Indicators calls the signal engine makes, so the chart and the numbers on the same
    /// screen cannot disagree: no second calculation path, no redrawn values.
    /// Shapes only - all text values sit in TextBlocks beside the chart.
    /// </summary>
    public class PriceChart : FrameworkElement
    {
        private List<Candle> _candles = new();
        private List<double> _ema20 = new(), _ema50 = new(), _ema200 = new();
        private List<double> _rsi = new(), _macd = new(), _macdSignal = new(), _adx = new();
        private double _swingHigh, _swingLow, _entry, _stop, _target;

        public int VisibleCandles { get; set; } = 90;

        private static readonly Brush Bg = new SolidColorBrush(Color.FromRgb(0x0F, 0x14, 0x1C));
        private static readonly Brush Up = new SolidColorBrush(Color.FromRgb(0x12, 0xB8, 0x86));
        private static readonly Brush Down = new SolidColorBrush(Color.FromRgb(0xF0, 0x42, 0x4F));
        private static readonly Pen GridPen = Frozen(Color.FromRgb(0x1E, 0x26, 0x33), 1);
        private static readonly Pen Ema20Pen = Frozen(Color.FromRgb(0x4C, 0x8D, 0xFF), 1.4);
        private static readonly Pen Ema50Pen = Frozen(Color.FromRgb(0xF0, 0xB4, 0x29), 1.4);
        private static readonly Pen Ema200Pen = Frozen(Color.FromRgb(0xB5, 0x7B, 0xFF), 1.4);
        private static readonly Pen SwingHighPen = Dashed(Color.FromRgb(0xF0, 0x42, 0x4F), 1.2);
        private static readonly Pen SwingLowPen = Dashed(Color.FromRgb(0x12, 0xB8, 0x86), 1.2);
        private static readonly Pen EntryPen = Frozen(Color.FromRgb(0xE9, 0xEE, 0xF7), 1.3);
        private static readonly Pen StopPen = Frozen(Color.FromRgb(0xFF, 0x6B, 0x6B), 1.9);
        private static readonly Pen TargetPen = Frozen(Color.FromRgb(0x2A, 0xE0, 0xA8), 1.9);
        private static readonly Pen RsiPen = Frozen(Color.FromRgb(0x4C, 0x8D, 0xFF), 1.3);
        private static readonly Pen MacdPen = Frozen(Color.FromRgb(0x4C, 0x8D, 0xFF), 1.3);
        private static readonly Pen SignalPen = Frozen(Color.FromRgb(0xF0, 0xB4, 0x29), 1.3);
        private static readonly Pen AdxPen = Frozen(Color.FromRgb(0xB5, 0x7B, 0xFF), 1.3);

        private static Pen Frozen(Color c, double t)
        {
            var p = new Pen(new SolidColorBrush(c), t);
            p.Freeze();
            return p;
        }

        private static Pen Dashed(Color c, double t)
        {
            var p = new Pen(new SolidColorBrush(c), t) { DashStyle = new DashStyle(new double[] { 4, 3 }, 0) };
            p.Freeze();
            return p;
        }

        public void SetData(
            List<Candle> candles,
            List<double> ema20, List<double> ema50, List<double> ema200,
            List<double> rsi, List<double> macd, List<double> macdSignal, List<double> adx,
            double swingHigh, double swingLow, double entry, double stop, double target)
        {
            _candles = candles ?? new List<Candle>();
            _ema20 = ema20; _ema50 = ema50; _ema200 = ema200;
            _rsi = rsi; _macd = macd; _macdSignal = macdSignal; _adx = adx;
            _swingHigh = swingHigh; _swingLow = swingLow;
            _entry = entry; _stop = stop; _target = target;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            var w = ActualWidth;
            var h = ActualHeight;
            if (w < 80 || h < 120) return;
            dc.DrawRectangle(Bg, null, new Rect(0, 0, w, h));
            if (_candles.Count < 5) return;

            var priceH = h * 0.56;
            var gap = 9.0;
            var paneH = (h - priceH - gap * 3) / 3.0;
            var rsiTop = priceH + gap;
            var macdTop = rsiTop + paneH + gap;
            var adxTop = macdTop + paneH + gap;

            var start = Math.Max(0, _candles.Count - VisibleCandles);
            var slice = _candles.Skip(start).ToList();
            var x0 = 4.0;
            var plotW = w - 8.0;

            // ---- price panel ----
            var hi = slice.Max(c => c.High);
            var lo = slice.Min(c => c.Low);
            foreach (var series in new[] { _ema20, _ema50, _ema200 })
                foreach (var v in series.Skip(start))
                    if (v > 0) { hi = Math.Max(hi, v); lo = Math.Min(lo, v); }
            var pad = Math.Max((hi - lo) * 0.06, 1e-9);
            hi += pad; lo -= pad;
            double Y(double price) => priceH - (price - lo) / (hi - lo) * priceH;

            for (var i = 1; i < 4; i++)
            {
                var y = priceH * i / 4.0;
                dc.DrawLine(GridPen, new Point(0, y), new Point(w, y));
            }

            var slot = plotW / slice.Count;
            var bodyW = Math.Max(2.0, slot * 0.62);
            for (var i = 0; i < slice.Count; i++)
            {
                var c = slice[i];
                var x = x0 + slot * i + slot / 2;
                var brush = c.Close >= c.Open ? Up : Down;
                dc.DrawLine(new Pen(brush, 1), new Point(x, Y(c.High)), new Point(x, Y(c.Low)));
                var top = Y(Math.Max(c.Open, c.Close));
                var bottom = Y(Math.Min(c.Open, c.Close));
                dc.DrawRectangle(brush, null, new Rect(x - bodyW / 2, top, bodyW, Math.Max(1.0, bottom - top)));
            }

            DrawSeries(dc, _ema20, start, x0, slot, priceH, lo, hi, Ema20Pen);
            DrawSeries(dc, _ema50, start, x0, slot, priceH, lo, hi, Ema50Pen);
            DrawSeries(dc, _ema200, start, x0, slot, priceH, lo, hi, Ema200Pen);

            // structural levels: the same swing values the stop and target were measured from
            var outside = new List<string>();
            DrawLevel(dc, _swingHigh, "قمة الحركة", w, Y, lo, hi, SwingHighPen, outside);
            DrawLevel(dc, _swingLow, "قاع الحركة", w, Y, lo, hi, SwingLowPen, outside);
            DrawLevel(dc, _entry, "الدخول", w, Y, lo, hi, EntryPen, outside);
            DrawLevel(dc, _stop, "وقف الخسارة", w, Y, lo, hi, StopPen, outside);
            DrawLevel(dc, _target, "الهدف الأول", w, Y, lo, hi, TargetPen, outside);

            // ---- RSI pane ----
            dc.DrawLine(GridPen, new Point(0, rsiTop), new Point(w, rsiTop));
            foreach (var level in new[] { 30.0, 70.0 })
            {
                var y = rsiTop + paneH - level / 100.0 * paneH;
                dc.DrawLine(GridPen, new Point(0, y), new Point(w, y));
            }
            DrawPaneSeries(dc, _rsi, start, x0, slot, rsiTop, paneH, 0, 100, RsiPen);

            // ---- MACD pane ----
            dc.DrawLine(GridPen, new Point(0, macdTop), new Point(w, macdTop));
            var macdVals = _macd.Skip(start).Concat(_macdSignal.Skip(start)).Where(v => !double.IsNaN(v)).ToList();
            if (macdVals.Count > 0)
            {
                var mMax = Math.Max(macdVals.Max(), 0);
                var mMin = Math.Min(macdVals.Min(), 0);
                var span = Math.Max(mMax - mMin, 1e-9);
                double My(double v) => macdTop + paneH - (v - mMin) / span * paneH;
                var zero = My(0);
                dc.DrawLine(GridPen, new Point(0, zero), new Point(w, zero));
                var hist = new Pen(new SolidColorBrush(Color.FromArgb(0x88, 0x9A, 0xA6, 0xB8)), 1);
                for (var i = 0; i < _macd.Count - start; i++)
                {
                    var v = _macd[start + i];
                    var x = x0 + slot * i + slot / 2;
                    var brush = v >= 0 ? Up : Down;
                    dc.DrawLine(new Pen(brush, Math.Max(1.0, bodyW * 0.5)), new Point(x, zero), new Point(x, My(v)));
                }
                DrawPaneSeries(dc, _macd, start, x0, slot, macdTop, paneH, mMin, mMax, MacdPen);
                DrawPaneSeries(dc, _macdSignal, start, x0, slot, macdTop, paneH, mMin, mMax, SignalPen);
            }

            // ---- ADX pane ----
            dc.DrawLine(GridPen, new Point(0, adxTop), new Point(w, adxTop));
            var adxVals = _adx.Skip(start).ToList();
            if (adxVals.Count > 0)
            {
                var aMax = Math.Max(60, adxVals.Max());
                var guide = adxTop + paneH - 22.0 / aMax * paneH;
                dc.DrawLine(GridPen, new Point(0, guide), new Point(w, guide));
                DrawPaneSeries(dc, _adx, start, x0, slot, adxTop, paneH, 0, aMax, AdxPen);
            }

            var note = outside.Count == 0
                ? "كل المستويات ظاهرة على الشارت (الدخول والوقف والهدف والقمة والقاع)."
                : "خارج نطاق الشارت: " + string.Join("، ", outside) + " — القيم مكتوبة فوق، والشارت مكبّر على حركة السعر عشان يفضل مقروء.";
            if (note != _lastNote)
            {
                _lastNote = note;
                NoteChanged?.Invoke(note);
            }
        }

        private string _lastNote = "";
        /// <summary>Raised after a render when the levels note changes, so the view can show it as text.</summary>
        public event Action<string>? NoteChanged;

        private static void DrawLevel(DrawingContext dc, double value, string name, double w,
            Func<double, double> y, double lo, double hi, Pen pen, List<string> outside)
        {
            if (value <= 0 || double.IsNaN(value)) return;
            if (value < lo || value > hi) { outside.Add(name); return; }
            var py = y(value);
            dc.DrawLine(pen, new Point(0, py), new Point(w, py));
        }

        private static void DrawSeries(DrawingContext dc, List<double> series, int start,
            double x0, double slot, double panelH, double lo, double hi, Pen pen)
        {
            if (series.Count <= start || hi <= lo) return;
            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                var first = true;
                for (var i = 0; i < series.Count - start; i++)
                {
                    var v = series[start + i];
                    if (v <= 0 || double.IsNaN(v)) continue;
                    var x = x0 + slot * i + slot / 2;
                    var y = panelH - (v - lo) / (hi - lo) * panelH;
                    if (first) { ctx.BeginFigure(new Point(x, y), false, false); first = false; }
                    else ctx.LineTo(new Point(x, y), true, false);
                }
            }
            geo.Freeze();
            dc.DrawGeometry(null, pen, geo);
        }

        private static void DrawPaneSeries(DrawingContext dc, List<double> series, int start,
            double x0, double slot, double top, double paneH, double lo, double hi, Pen pen)
        {
            if (series.Count <= start || hi <= lo) return;
            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                var first = true;
                for (var i = 0; i < series.Count - start; i++)
                {
                    var v = series[start + i];
                    if (double.IsNaN(v)) continue;
                    var x = x0 + slot * i + slot / 2;
                    var y = top + paneH - (v - lo) / (hi - lo) * paneH;
                    if (first) { ctx.BeginFigure(new Point(x, y), false, false); first = false; }
                    else ctx.LineTo(new Point(x, y), true, false);
                }
            }
            geo.Freeze();
            dc.DrawGeometry(null, pen, geo);
        }
    }
}
