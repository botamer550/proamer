using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ProTradingApp.Services
{
    /// <summary>One rule's verdict on one signal, with the reason shown on screen.</summary>
    public class RuleResult
    {
        public string RuleId { get; set; } = "";
        public string NameAr { get; set; } = "";
        public bool Passed { get; set; } = true;
        public bool Applied { get; set; } = true;      // false when the data a rule needs is missing
        public string Reason { get; set; } = "";
    }

    public class FilteredSignal
    {
        public Signal Signal { get; set; } = new();
        public List<RuleResult> Rules { get; set; } = new();
        public bool Accepted => Rules.All(r => r.Passed);
        public double RankScore { get; set; }
        public string RankBasis { get; set; } = "";

        public int FailedCount => Rules.Count(r => !r.Passed);
        public string FailedRulesShort => string.Join(" + ", Rules.Where(r => !r.Passed).Select(r => r.NameAr));
        public string RejectionSummary => string.Join(" · ", Rules.Where(r => !r.Passed).Select(r => r.Reason));
        public string StatusAr => Accepted ? "مقبولة" : "مرفوضة";
        public string StatusColor => Accepted ? "#12B886" : "#F0424F";
        public string Symbol => Signal.Symbol;
        public string DirectionAr => Signal.DirectionAr;
        public string DirectionColor => Signal.DirectionColor;
        public string ConfidenceText => Signal.ConfidenceText;
        public string RrText => Signal.RrText;
        public string RankText => RankScore.ToString("N1", CultureInfo.InvariantCulture);
    }

    public class FilterSettings
    {
        /// <summary>Maximum number of accepted signals that may be traded in one local day.</summary>
        public int MaxTradesPerDay { get; set; } = 5;

        /// <summary>Minimum measured reward-to-risk for an accepted signal.</summary>
        public double MinRewardRisk { get; set; } = 2.0;

        /// <summary>Preferred trading window per instrument, local Cairo time, 24h.</summary>
        public Dictionary<string, (int StartHour, int EndHour)> Sessions { get; set; } = new()
        {
            ["XAUUSD"] = (12, 21),
            ["EURUSD"] = (9, 18),
            ["GBPUSD"] = (9, 18),
            ["USDJPY"] = (1, 10),
            ["USDCHF"] = (9, 18),
            ["AUDUSD"] = (0, 9),
            ["USDCAD"] = (14, 22),
            ["EURJPY"] = (1, 10),
            ["GBPJPY"] = (1, 10),
        };

        public (int StartHour, int EndHour) SessionFor(string symbol) =>
            Sessions.TryGetValue(symbol, out var s) ? s : (0, 24);
    }

    /// <summary>
    /// The rejection layer. It runs on the signal the engine produced and either accepts it or
    /// rejects it with a stated reason. It never invents data: a rule whose input is missing
    /// reports that it was not applied instead of guessing, and the screen says so.
    /// </summary>
    public class SignalFilterEngine
    {
        public FilterSettings Settings { get; } = new();

        /// <summary>Accepted signals already counted today, and trades opened today from history.</summary>
        public int AcceptedToday { get; set; }
        public int TradesOpenedToday { get; set; }

        public FilteredSignal Evaluate(Signal signal, DateTime localNow)
        {
            var result = new FilteredSignal { Signal = signal };
            var ind = signal.Indicators;

            // 1) H4 must not oppose the signal.
            var h4 = signal.MtfAlignment.TryGetValue("H4", out var h) ? h : "NEUTRAL";
            var h4Opposes = (signal.Direction == "BUY" && h4 == "SELL") || (signal.Direction == "SELL" && h4 == "BUY");
            result.Rules.Add(new RuleResult
            {
                RuleId = "h4_opposed",
                NameAr = "اتجاه H4 معاكس",
                Passed = !h4Opposes,
                Reason = h4Opposes
                    ? $"H4 معاكس للإشارة ({DirAr(h4)}) فالإشارة مرفوضة"
                    : $"H4 مش معاكس ({DirAr(h4)})",
            });

            // 2) An extended candle rejects the signal.
            var distOk = true;
            var bodyOk = true;
            var extendedApplied = ind != null && ind.Ema20 > 0 && ind.Atr14 > 0;
            if (extendedApplied)
            {
                var distance = Math.Abs(ind.Price - ind.Ema20);
                distOk = distance <= 2.0 * ind.Atr14;
                if (ind.LastBody > 0 && ind.AverageBody > 0)
                    bodyOk = ind.LastBody <= 1.8 * ind.AverageBody;
            }
            result.Rules.Add(new RuleResult
            {
                RuleId = "extended_candle",
                NameAr = "شمعة ممتدة",
                Applied = extendedApplied,
                Passed = !extendedApplied || (distOk && bodyOk),
                Reason = !extendedApplied
                    ? "مفيش بيانات كفاية (EMA20/ATR) فالقاعدة ما اتطبقتش"
                    : !distOk
                        ? $"السعر بعيد عن EMA20 أكتر من ضعف التقلب ({Fmt(Math.Abs(ind!.Price - ind.Ema20))} مقابل {Fmt(2 * ind.Atr14)})"
                        : !bodyOk
                            ? $"جسم آخر شمعة أكبر من 1.8× متوسط الأجسام ({Fmt(ind!.LastBody)} مقابل {Fmt(1.8 * ind.AverageBody)})"
                            : $"السعر قريب من EMA20 وجسم الشمعة طبيعي",
            });

            // 3) ADX below 22 means ranging: no trend signals.
            var adxApplied = ind != null && ind.Adx14 > 0;
            var ranging = adxApplied && ind!.Adx14 < 22;
            result.Rules.Add(new RuleResult
            {
                RuleId = "ranging_market",
                NameAr = "سوق عرضي",
                Applied = adxApplied,
                Passed = !ranging,
                Reason = !adxApplied
                    ? "مفيش ADX فالقاعدة ما اتطبقتش"
                    : ranging
                        ? $"ADX = {ind!.Adx14:N1} أقل من 22: سوق عرضي، مفيش إشارات اتجاه — الفرص تتبني على مستويات البروفايل الحجمي"
                        : $"ADX = {ind!.Adx14:N1} فيه اتجاه واضح",
            });

            // 4) Entry must sit inside the 38-62% Fibonacci zone of the last swing.
            var swingApplied = ind != null && ind.SwingHigh > 0 && ind.SwingLow > 0 && ind.SwingHigh > ind.SwingLow;
            var inZone = true;
            var zoneText = "";
            if (swingApplied)
            {
                var range = ind!.SwingHigh - ind.SwingLow;
                var low = ind.SwingLow + range * 0.38;
                var high = ind.SwingLow + range * 0.62;
                inZone = signal.EntryPrice >= Math.Min(low, high) && signal.EntryPrice <= Math.Max(low, high);
                zoneText = $"منطقة {Fmt(low)} – {Fmt(high)}";
            }
            result.Rules.Add(new RuleResult
            {
                RuleId = "fib_zone",
                NameAr = "منطقة فيبوناتشي 38–62%",
                Applied = swingApplied,
                Passed = !swingApplied || inZone,
                Reason = !swingApplied
                    ? "مفيش قمة وقاع واضحين للحركة الأخيرة فالقاعدة ما اتطبقتش"
                    : inZone ? $"الدخول جوه {zoneText}" : $"الدخول خارج {zoneText}",
            });

            // 5) Reward-to-risk measured from a real swing level, fixed multiple only as a labelled fallback.
            var measuredRr = 0.0;
            var swingRrApplied = false;
            if (signal.RewardRiskIsMeasured && signal.MeasuredRewardRisk > 0)
            {
                // The engine already measured it against a structural level.
                measuredRr = signal.MeasuredRewardRisk;
                swingRrApplied = true;
            }
            else if (swingApplied && signal.StopLoss > 0)
            {
                var risk = Math.Abs(signal.EntryPrice - signal.StopLoss);
                var target = signal.Direction == "SELL" ? ind!.SwingLow : ind!.SwingHigh;
                var reward = Math.Abs(target - signal.EntryPrice);
                measuredRr = risk > 0 ? reward / risk : 0;
                swingRrApplied = measuredRr > 0;
            }
            var rrUsed = swingRrApplied ? measuredRr : signal.RiskReward;
            result.Rules.Add(new RuleResult
            {
                RuleId = "reward_risk",
                NameAr = "المخاطرة/العائد",
                Applied = true,
                Passed = rrUsed >= Settings.MinRewardRisk,
                Reason = swingRrApplied
                    ? $"محسوبة من مستويين حقيقيين: {rrUsed:N2} : 1 (المطلوب {Settings.MinRewardRisk:N1}) — {signal.LevelsBasis}"
                    : $"بديل مش قياس: {rrUsed:N2} : 1 (المطلوب {Settings.MinRewardRisk:N1}) — {signal.LevelsBasis}",
            });
            result.Signal.MeasuredRewardRisk = rrUsed;
            result.Signal.RewardRiskIsMeasured = swingRrApplied;

            // 6) Daily cap and preferred session.
            result.Rules.Add(new RuleResult
            {
                RuleId = "daily_cap",
                NameAr = "حد الصفقات اليومي",
                Passed = AcceptedToday < Settings.MaxTradesPerDay,
                Reason = AcceptedToday < Settings.MaxTradesPerDay
                    ? $"مقبول النهاردة {AcceptedToday} من {Settings.MaxTradesPerDay}"
                    : $"وصلت الحد اليومي ({Settings.MaxTradesPerDay}) فمفيش إشارات جديدة النهاردة",
            });

            var session = Settings.SessionFor(signal.Symbol);
            var hour = localNow.Hour;
            var inSession = session.StartHour <= session.EndHour
                ? hour >= session.StartHour && hour < session.EndHour
                : hour >= session.StartHour || hour < session.EndHour;
            result.Rules.Add(new RuleResult
            {
                RuleId = "session",
                NameAr = "جلسة الأصل",
                Passed = inSession,
                Reason = inSession
                    ? $"جوه جلسة {signal.Symbol} ({session.StartHour:00}:00–{session.EndHour:00}:00)"
                    : $"بره جلسة {signal.Symbol} ({session.StartHour:00}:00–{session.EndHour:00}:00)",
            });

            // Ranking, only for survivors: confidence, analyst agreement and measured R:R.
            var aligned = signal.Analysts.Count(a => a.Direction == signal.Direction);
            var total = Math.Max(1, signal.Analysts.Count);
            result.RankScore = Math.Round(
                signal.Confidence * 0.5 + (aligned / (double)total) * 30 + Math.Min(rrUsed, 4) * 5, 1);
            result.RankBasis = $"ثقة {Math.Round(signal.Confidence)}% · توافق {aligned}/{total} · R:R {rrUsed:N2}" +
                               (swingRrApplied ? " (مقاس)" : " (ثابت)");
            return result;
        }

        private static string DirAr(string d) => d == "BUY" ? "شراء" : d == "SELL" ? "بيع" : "محايد";
        private static string Fmt(double v) => v.ToString("N2", CultureInfo.InvariantCulture);
    }
}
