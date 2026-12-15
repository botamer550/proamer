using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ProTradingApp.Services
{
    /// <summary>
    /// Demo data that mirrors the shapes the local server returns, so every screen can be
    /// built and inspected without touching a broker, a key or the opaque server binary.
    /// Everything here is clearly labelled as sample data in the UI.
    /// </summary>
    public static class MockData
    {
        public static List<Quote> Quotes()
        {
            return new List<Quote>
            {
                new() { Symbol = "XAUUSD", Bid = 2341.05, Ask = 2341.35, Mid = 2341.20, ChangePct = 0.62, Digits = 2 },
                new() { Symbol = "EURUSD", Bid = 1.08415, Ask = 1.08425, Mid = 1.08420, ChangePct = -0.14, Digits = 5 },
                new() { Symbol = "GBPUSD", Bid = 1.26840, Ask = 1.26855, Mid = 1.26848, ChangePct = 0.21, Digits = 5 },
                new() { Symbol = "USDJPY", Bid = 151.842, Ask = 151.855, Mid = 151.849, ChangePct = 0.35, Digits = 3 },
                new() { Symbol = "USDCHF", Bid = 0.88420, Ask = 0.88435, Mid = 0.88428, ChangePct = -0.08, Digits = 5 },
                new() { Symbol = "AUDUSD", Bid = 0.65910, Ask = 0.65922, Mid = 0.65916, ChangePct = -0.27, Digits = 5 },
                new() { Symbol = "USDCAD", Bid = 1.35870, Ask = 1.35882, Mid = 1.35876, ChangePct = 0.11, Digits = 5 },
                new() { Symbol = "EURJPY", Bid = 164.640, Ask = 164.658, Mid = 164.649, ChangePct = 0.19, Digits = 3 },
                new() { Symbol = "GBPJPY", Bid = 192.610, Ask = 192.634, Mid = 192.622, ChangePct = 0.44, Digits = 3 },
            };
        }

        public static AccountSummary Account()
        {
            return new AccountSummary
            {
                Balance = 10482.60,
                Equity = 10509.85,
                FloatingPnl = 27.25,
                MarginUsed = 421.30,
                FreeMargin = 10088.55,
                Leverage = 100,
                TotalTrades = 42,
                WinningTrades = 27,
                LosingTrades = 15,
                GrossProfit = 1284.40,
                GrossLoss = -802.20,
                Mode = "PAPER",
                BrokerLabel = "Paper (ديمو)",
            };
        }

        public static List<Position> Positions()
        {
            var now = DateTimeOffset.Now.ToUnixTimeSeconds();
            return new List<Position>
            {
                new() { Id = "ORD-7A21C4", Symbol = "XAUUSD", Direction = "BUY", Volume = 0.10, EntryPrice = 2338.40, CurrentPrice = 2341.20,
                        StopLoss = 2332.10, TakeProfit = 2349.80, OpenedAt = now - 5400, PnlUsd = 28.00, PnlPips = 28, Confidence = 78, Timeframe = "H1", Source = "BOT" },
                new() { Id = "ORD-3E88B1", Symbol = "EURUSD", Direction = "SELL", Volume = 0.20, EntryPrice = 1.08490, CurrentPrice = 1.08420,
                        StopLoss = 1.08760, TakeProfit = 1.08010, OpenedAt = now - 2100, PnlUsd = 14.00, PnlPips = 7, Confidence = 71, Timeframe = "M15", Source = "BOT" },
                new() { Id = "ORD-91DF02", Symbol = "USDJPY", Direction = "BUY", Volume = 0.15, EntryPrice = 151.905, CurrentPrice = 151.849,
                        StopLoss = 151.410, TakeProfit = 152.880, OpenedAt = now - 600, PnlUsd = -14.75, PnlPips = -5.6, Confidence = 66, Timeframe = "H1", Source = "MANUAL" },
            };
        }

        public static List<ClosedTrade> History()
        {
            var now = DateTimeOffset.Now.ToUnixTimeSeconds();
            return new List<ClosedTrade>
            {
                new() { Id = "ORD-5C11AA", Symbol = "XAUUSD", Direction = "BUY", Volume = 0.10, EntryPrice = 2327.10, ExitPrice = 2336.40,
                        OpenedAt = now - 26000, ClosedAt = now - 17400, PnlUsd = 93.00, PnlPips = 93, CloseReason = "TAKE_PROFIT", Timeframe = "H1", Source = "BOT" },
                new() { Id = "ORD-2B7F13", Symbol = "GBPUSD", Direction = "SELL", Volume = 0.10, EntryPrice = 1.27020, ExitPrice = 1.27240,
                        OpenedAt = now - 36000, ClosedAt = now - 28800, PnlUsd = -22.00, PnlPips = -22, CloseReason = "STOP_LOSS", Timeframe = "H1", Source = "BOT" },
                new() { Id = "ORD-8D40E7", Symbol = "USDJPY", Direction = "SELL", Volume = 0.20, EntryPrice = 152.140, ExitPrice = 151.760,
                        OpenedAt = now - 50400, ClosedAt = now - 43200, PnlUsd = 50.10, PnlPips = 38, CloseReason = "TAKE_PROFIT_1", Timeframe = "M15", Source = "BOT" },
                new() { Id = "ORD-6F90C2", Symbol = "EURUSD", Direction = "BUY", Volume = 0.15, EntryPrice = 1.08240, ExitPrice = 1.08110,
                        OpenedAt = now - 72000, ClosedAt = now - 68400, PnlUsd = -19.50, PnlPips = -13, CloseReason = "STOP_LOSS", Timeframe = "M5", Source = "MANUAL" },
                new() { Id = "ORD-1A33D8", Symbol = "XAUUSD", Direction = "SELL", Volume = 0.05, EntryPrice = 2318.90, ExitPrice = 2311.40,
                        OpenedAt = now - 86400, ClosedAt = now - 79200, PnlUsd = 37.50, PnlPips = 75, CloseReason = "TAKE_PROFIT_2", Timeframe = "H4", Source = "BOT" },
                new() { Id = "ORD-9E05B6", Symbol = "AUDUSD", Direction = "BUY", Volume = 0.30, EntryPrice = 0.66120, ExitPrice = 0.66010,
                        OpenedAt = now - 100800, ClosedAt = now - 97200, PnlUsd = -33.00, PnlPips = -11, CloseReason = "MANUAL_CLOSE", Timeframe = "H1", Source = "MANUAL" },
            };
        }

        private static readonly (string Id, string Ar, string En, double Weight)[] AnalystMeta =
        {
            ("trend_structure", "محلل الاتجاه والهيكل", "Trend & Structure Analyst", 0.213),
            ("momentum_oscillators", "محلل الزخم والمذبذبات", "Momentum & Oscillators Analyst", 0.180),
            ("price_action_smc", "محلل حركة السعر والسيولة", "Price Action & SMC Analyst", 0.180),
            ("volatility_risk", "محلل التقلب والمخاطر", "Volatility & Risk Analyst", 0.115),
            ("macro_strength", "محلل قوة العملات", "Macro Strength Analyst", 0.107),
            ("volume_profile", "محلل البروفايل الحجمي", "Volume Profile Analyst", 0.082),
            ("correlation_risk", "محلل الارتباط بين الأزواج", "Correlation Risk Analyst", 0.066),
            ("wyckoff_structure", "محلل وايكوف", "Wyckoff Structure Analyst", 0.057),
        };

        public static Signal Signal(string symbol, string timeframe)
        {
            var seed = Math.Abs(symbol.GetHashCode() + timeframe.GetHashCode());
            var rnd = new Random(seed);
            var basePrice = symbol switch
            {
                "XAUUSD" => 2341.20,
                "EURUSD" => 1.08420,
                "GBPUSD" => 1.26848,
                "USDJPY" => 151.849,
                "USDCHF" => 0.88428,
                "AUDUSD" => 0.65916,
                "USDCAD" => 1.35876,
                "EURJPY" => 164.649,
                _ => 192.622,
            };
            var digits = symbol == "XAUUSD" ? 2 : symbol.Contains("JPY") ? 3 : 5;
            var pip = symbol == "XAUUSD" ? 0.1 : symbol.Contains("JPY") ? 0.01 : 0.0001;
            var dir = rnd.Next(0, 3) == 0 ? "SELL" : "BUY";
            var score = Math.Round((rnd.NextDouble() * 60 + 12) * (dir == "BUY" ? 1 : -1), 1);
            var confidence = Math.Round(52 + Math.Abs(score) * 0.42 + rnd.NextDouble() * 8);
            var slDist = symbol == "XAUUSD" ? 6.2 : symbol.Contains("JPY") ? 0.42 : 0.0032;
            var isSell = dir == "SELL";
            var sl = isSell ? basePrice + slDist : basePrice - slDist;
            var tp1 = isSell ? basePrice - slDist * 1.35 : basePrice + slDist * 1.35;
            var tp2 = isSell ? basePrice - slDist * 2.25 : basePrice + slDist * 2.25;
            var tp3 = isSell ? basePrice - slDist * 3.4 : basePrice + slDist * 3.4;

            var signal = new Signal
            {
                Symbol = symbol,
                Timeframe = timeframe,
                Direction = dir,
                Strength = confidence >= 74 ? "STRONG_" + dir : dir,
                Confidence = confidence,
                WinProbability = Math.Round(44 + (confidence - 35) * 0.56, 0),
                CompositeScore = score,
                EntryPrice = Math.Round(basePrice, digits),
                StopLoss = Math.Round(sl, digits),
                TakeProfit1 = Math.Round(tp1, digits),
                TakeProfit2 = Math.Round(tp2, digits),
                TakeProfit3 = Math.Round(tp3, digits),
                RiskReward = Math.Round(2.25, 2),
                SlPips = Math.Round(slDist / pip, 1),
                SuggestedLot = Math.Round(0.05 + rnd.NextDouble() * 0.2, 2),
                GeneratedAt = DateTimeOffset.Now.ToUnixTimeSeconds(),
                DataSource = "بيانات تجريبية",
                MtfAlignment = new Dictionary<string, string> { ["M15"] = dir, ["H1"] = dir, ["H4"] = rnd.Next(0, 4) == 0 ? "NEUTRAL" : dir },
            };

            var reasonBank = new Dictionary<string, string[]>
            {
                ["trend_structure"] = new[] { $"السعر فوق EMA200 ({(basePrice * 0.995).ToString("N" + digits, CultureInfo.InvariantCulture)}) وADX=27 يأكد الاتجاه", "السعر تحت EMA200 وADX=19 يعني مرحلة تجميع" },
                ["momentum_oscillators"] = new[] { "RSI=58 وMACD فوق خط الصفر، الزخم في صالح الحركة", "RSI=46 مع تقاطع MACD سلبي، الزخم ضعيف" },
                ["price_action_smc"] = new[] { "كسر قمة سابقة مع إعادة اختبار ناجحة عند منطقة العرض", "سيولة مأخوذة فوق قمة سابقة ثم رجوع داخل النطاق" },
                ["volatility_risk"] = new[] { "ATR في النطاق الطبيعي، حجم الصفقة المقترح 0.12 لوت", "تقلب مرتفع قبل خبر، الأفضل تقليل الحجم" },
                ["macro_strength"] = new[] { "قوة الدولار −0.4 مقابل قوة الذهب +0.6", "الدولار أقوى من العملة المقابلة بفارق 0.5" },
                ["volume_profile"] = new[] { "السعر يتداول فوق POC (نقطة التحكم الحجمية) بقليل", "السعر داخل منطقة القيمة VAH/VAL، لا حافة واضحة" },
                ["correlation_risk"] = new[] { "ارتباط متوسط مع سلة الأزواج، مش تكرار لصفقة مفتوحة", "ارتباط عالي مع صفقة مفتوحة، خطر تركيز" },
                ["wyckoff_structure"] = new[] { "مرحلة Markup مع أحجام صاعدة تدريجية", "مرحلة Distribution، إشارات ضعف في الطلب" },
            };

            for (int i = 0; i < AnalystMeta.Length; i++)
            {
                var meta = AnalystMeta[i];
                var voteDir = i < 4 ? dir : (rnd.Next(0, 5) == 0 ? (dir == "BUY" ? "SELL" : "BUY") : (rnd.Next(0, 4) == 0 ? "NEUTRAL" : dir));
                var voteScore = voteDir == "NEUTRAL" ? Math.Round(rnd.NextDouble() * 8 - 4, 1)
                    : Math.Round((28 + rnd.NextDouble() * 58) * (voteDir == "BUY" ? 1 : -1), 1);
                var reasons = reasonBank[meta.Id];
                signal.Analysts.Add(new AnalystVote
                {
                    AnalystId = meta.Id,
                    NameAr = meta.Ar,
                    NameEn = meta.En,
                    Direction = voteDir,
                    Score = voteScore,
                    Confidence = Math.Round(45 + Math.Abs(voteScore) * 0.5),
                    Weight = meta.Weight,
                    ReasonsAr = new List<string> { voteDir == "BUY" ? reasons[0] : reasons[1] },
                });
            }
            return signal;
        }

        public static List<Signal> Scan(string timeframe)
        {
            var list = new List<Signal>();
            foreach (var q in Quotes())
                list.Add(Signal(q.Symbol, timeframe));
            return list.OrderByDescending(s => Math.Abs(s.CompositeScore)).ToList();
        }
    }

    /// <summary>
    /// Scripted demo feed: opens and closes trades on a timer so the trade board and the
    /// notification path can be exercised end to end without a broker.
    /// </summary>
    public class MockFeed
    {
        private readonly DateTime _start = DateTime.Now;
        private readonly List<Position> _positions;
        private readonly List<ClosedTrade> _history;
        private bool _opened2, _closed1, _opened3, _closed2;

        public MockFeed()
        {
            _positions = MockData.Positions();
            _history = MockData.History();
        }

        public List<Position> Positions => _positions.ToList();
        public List<ClosedTrade> History => _history.ToList();

        public void Tick()
        {
            var elapsed = (DateTime.Now - _start).TotalSeconds;
            var now = DateTimeOffset.Now.ToUnixTimeSeconds();

            if (elapsed > 6 && !_closed1)
            {
                _closed1 = true;
                Close("ORD-3E88B1", 1.08010, 14.00, 7, "TAKE_PROFIT", now);
            }
            if (elapsed > 14 && !_opened2)
            {
                _opened2 = true;
                _positions.Add(new Position
                {
                    Id = "ORD-C41B77", Symbol = "GBPUSD", Direction = "SELL", Volume = 0.10,
                    EntryPrice = 1.26890, CurrentPrice = 1.26848, StopLoss = 1.27160, TakeProfit = 1.26340,
                    OpenedAt = now, PnlUsd = 4.20, PnlPips = 4.2, Confidence = 74, Timeframe = "M5", Source = "BOT",
                });
            }
            if (elapsed > 24 && !_closed2)
            {
                _closed2 = true;
                Close("ORD-91DF02", 151.420, -48.55, -18.5, "STOP_LOSS", now);
            }
            if (elapsed > 32 && !_opened3)
            {
                _opened3 = true;
                _positions.Add(new Position
                {
                    Id = "ORD-EE20A9", Symbol = "XAUUSD", Direction = "BUY", Volume = 0.05,
                    EntryPrice = 2341.20, CurrentPrice = 2341.60, StopLoss = 2335.00, TakeProfit = 2352.00,
                    OpenedAt = now, PnlUsd = 2.00, PnlPips = 4, Confidence = 69, Timeframe = "H1", Source = "BOT",
                });
            }
        }

        private void Close(string id, double exit, double pnlUsd, double pnlPips, string reason, long now)
        {
            var pos = _positions.Find(p => p.Id == id);
            if (pos == null) return;
            _positions.Remove(pos);
            _history.Insert(0, new ClosedTrade
            {
                Id = pos.Id, Symbol = pos.Symbol, Direction = pos.Direction, Volume = pos.Volume,
                EntryPrice = pos.EntryPrice, ExitPrice = exit, OpenedAt = pos.OpenedAt, ClosedAt = now,
                PnlUsd = pnlUsd, PnlPips = pnlPips, CloseReason = reason, Timeframe = pos.Timeframe, Source = pos.Source,
            });
        }
    }
}
