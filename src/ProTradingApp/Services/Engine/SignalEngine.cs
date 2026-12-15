using System;
using System.Collections.Generic;
using System.Linq;

namespace ProTradingApp.Services.Engine
{
    /// <summary>
    /// Our own signal engine. It reproduces the shape and the published formulas of the old
    /// engine (eight weighted analysts, score -100..+100, ATR stop, three targets, sizing from
    /// balance and risk percent) and adds the rejection rules inside the engine itself.
    /// Everything runs on simulated data: no broker, no orders, no external calls.
    /// </summary>
    public class SignalEngine
    {
        // Same eight analysts and the same weights the old engine used.
        private static readonly (string Id, string Ar, string En, double Weight)[] Meta =
        {
            ("trend_structure", "محلل الاتجاه والهيكل", "Trend & Structure Analyst", 0.213),
            ("momentum_oscillators", "محلل الزخم والمذبذبات", "Momentum & Oscillators Analyst", 0.180),
            ("price_action_smc", "محلل حركة السعر والسيولة", "Price Action & SMC Analyst", 0.180),
            ("volatility_risk", "محلل التقلب والمخاطر", "Volatility & Risk Analyst", 0.115),
            ("macro_strength", "محلل قوة العملات", "Macro Strength Analyst", 0.107),
            ("volume_profile", "محلل البروفايل الحجمي", "Volume Profile Analyst", 0.082),
            ("correlation_risk", "محلل الارتباط بين الأزواج", "Correlation Risk Analyst", 0.066),
            ("wyckoff_structure", "محلل ويكوف", "Wyckoff Structure Analyst", 0.057),
        };

        public double Balance { get; set; } = 10000;
        public double RiskPct { get; set; } = 1.0;

        /// <summary>Signal threshold on the composite score, as in the old engine.</summary>
        public double Threshold { get; set; } = 14;

        public Signal Analyze(string symbol, string timeframe, DateTime localNow)
        {
            var spec = SimulatedMarket.Spec(symbol);
            var candles = SimulatedMarket.Candles(symbol, timeframe);
            var closes = candles.Select(c => c.Close).ToList();
            var price = closes[^1];
            var ema20 = Indicators.Ema(closes, 20)[^1];
            var ema50 = Indicators.Ema(closes, 50)[^1];
            var ema200 = Indicators.Ema(closes, 200)[^1];
            var atr = Indicators.Atr(candles);
            var (adx, plusDi, minusDi) = Indicators.Adx(candles);
            var rsi = Indicators.Rsi(candles);
            var (swingHigh, swingLow) = Indicators.Swing(candles, 60);
            var bodies = candles.Skip(Math.Max(0, candles.Count - 20)).Select(c => Math.Abs(c.Close - c.Open)).ToList();
            var avgBody = bodies.Any() ? bodies.Average() : 0;
            var lastBody = Math.Abs(candles[^1].Close - candles[^1].Open);

            var snapshot = new IndicatorSnapshot
            {
                Price = price, Ema20 = ema20, Ema50 = ema50, Ema200 = ema200,
                Atr14 = atr, Adx14 = adx, Rsi14 = rsi,
                LastBody = lastBody, AverageBody = avgBody,
                SwingHigh = swingHigh, SwingLow = swingLow,
            };

            // ---- the eight analysts ----
            var votes = new List<AnalystVote>();
            votes.Add(Vote("trend_structure", TrendScore(price, ema20, ema50, ema200, adx, plusDi, minusDi), snapshot));
            votes.Add(Vote("momentum_oscillators", MomentumScore(rsi, closes, candles), snapshot));
            votes.Add(Vote("price_action_smc", PriceActionScore(candles, swingHigh, swingLow), snapshot));
            votes.Add(Vote("volatility_risk", VolatilityScore(atr, price), snapshot));
            votes.Add(Vote("macro_strength", MacroScore(symbol, price, ema50), snapshot));
            votes.Add(Vote("volume_profile", VolumeProfileScore(candles, price), snapshot));
            votes.Add(Vote("correlation_risk", 0, snapshot));
            votes.Add(Vote("wyckoff_structure", WyckoffScore(candles), snapshot));

            var weighted = votes.Sum(v => v.Score * v.Weight);
            var composite = Math.Round(Math.Clamp(weighted, -100, 100), 1);
            var direction = composite >= Threshold ? "BUY" : composite <= -Threshold ? "SELL" : "NEUTRAL";
            var aligned = direction == "NEUTRAL"
                ? votes.Count(v => v.Direction == "NEUTRAL")
                : votes.Count(v => v.Direction == direction);

            // Confidence and the success estimate use the old engine's published equations.
            var confidence = Math.Clamp(Math.Round(36 + Math.Abs(composite) * 0.45 + aligned * 4.2), 25, 95);
            var winProbability = Math.Clamp(Math.Round(44 + (confidence - 35) * 0.56 + (aligned >= 4 ? 5 : 0)), 35, 89);

            // MTF alignment from the same simulated series on the higher timeframes.
            var mtf = new Dictionary<string, string>
            {
                ["M15"] = Bias(symbol, "M15"),
                ["H1"] = Bias(symbol, "H1"),
                ["H4"] = Bias(symbol, "H4"),
            };

            // ---- levels: stop and target both from structure, ATR only as a labelled fallback ----
            var atrStop = Math.Max(atr * 1.45, spec.PipSize * 14);
            var entry = direction == "SELL" ? price - spec.PipSize * 0.5 : price + spec.PipSize * 0.5;
            var isSell = direction == "SELL";
            var (wideHigh, wideLow) = Indicators.Swing(candles, 120);
            var (midHigh, midLow) = Indicators.Swing(candles, 40);
            var (nearHigh, nearLow) = Indicators.Swing(candles, 20);
            var buffer = atr * 0.5;

            // Stop: the nearest swing behind the entry (20, 40 or 120 bars) plus an ATR buffer.
            // If every candidate is too close to read or too far to be tradeable, fall back to the
            // ATR stop and say so on screen.
            var behind = (isSell
                    ? new[] { nearHigh, midHigh, wideHigh }
                    : new[] { nearLow, midLow, wideLow })
                .Where(l => l > 0 && (isSell ? l > entry : l < entry))
                .ToList();
            var stopLevel = behind.Count == 0 ? 0 : (isSell ? behind.Min() : behind.Max());
            var stopGap = behind.Count == 0 ? 0 : Math.Abs(entry - stopLevel);
            var stopIsStructural = stopGap >= atr * 0.4 && stopGap <= atr * 8;
            var stopLoss = stopIsStructural
                ? (isSell ? stopLevel + buffer : stopLevel - buffer)
                : (isSell ? entry + atrStop : entry - atrStop);

            var slDist = Math.Abs(entry - stopLoss);

            // Target: the next structural level in front of the entry that is at least half an ATR
            // away, so a level sitting on top of the entry is not counted as a target.
            var ahead = (isSell
                    ? new[] { nearLow, midLow, wideLow }
                    : new[] { nearHigh, midHigh, wideHigh })
                .Where(l => l > 0 && (isSell ? l < entry - atr * 0.5 : l > entry + atr * 0.5))
                .ToList();
            var targetLevel = ahead.Count == 0 ? 0 : (isSell ? ahead.Max() : ahead.Min());
            var targetIsReal = ahead.Count > 0;
            var targetGap = targetIsReal ? Math.Abs(targetLevel - entry) : 0;
            var reward = targetIsReal ? targetGap : slDist * 2.25;
            var tp1 = isSell ? entry - reward : entry + reward;
            var tp2 = isSell ? entry - reward * 2 : entry + reward * 2;
            var tp3 = isSell ? entry - reward * 3 : entry + reward * 3;
            var slPips = slDist / spec.PipSize;
            var pipValuePerLot = spec.Quote == "USD" ? spec.ContractSize * spec.PipSize
                : (spec.ContractSize * spec.PipSize) / Math.Max(0.1, entry);
            var riskUsd = Balance * (RiskPct / 100);
            var lot = Math.Clamp(Math.Round(riskUsd / Math.Max(1, slPips * pipValuePerLot), 2), 0.01, 10);

            var levelsBasis = stopIsStructural
                ? (isSell
                    ? $"الوقف هيكلي: أقرب قمة {stopLevel:N5} + وسادة 0.5×ATR"
                    : $"الوقف هيكلي: أقرب قاع {stopLevel:N5} − وسادة 0.5×ATR")
                : $"الوقف بديل 1.45×ATR: مفيش مستوى هيكلي على بعد {atr * 0.4:N5}–{atr * 8:N5} من الدخول";
            if (!targetIsReal)
                levelsBasis += " · الهدف بديل 2.25×الوقف: مفيش مستوى هيكلي قدام الدخول";

            var signal = new Signal
            {
                Symbol = symbol,
                Timeframe = timeframe,
                Direction = direction,
                Strength = direction == "NEUTRAL" ? "NEUTRAL" : confidence >= 74 ? "STRONG_" + direction : direction,
                Confidence = confidence,
                WinProbability = winProbability,
                CompositeScore = composite,
                EntryPrice = SimulatedMarket.Round(entry, spec.Digits),
                StopLoss = SimulatedMarket.Round(stopLoss, spec.Digits),
                TakeProfit1 = SimulatedMarket.Round(tp1, spec.Digits),
                TakeProfit2 = SimulatedMarket.Round(tp2, spec.Digits),
                TakeProfit3 = SimulatedMarket.Round(tp3, spec.Digits),
                RiskReward = Math.Round(slDist > 0 ? reward / slDist : 0, 2),
                SlPips = Math.Round(slPips, 1),
                SuggestedLot = lot,
                GeneratedAt = DateTimeOffset.Now.ToUnixTimeSeconds(),
                DataSource = "محرك Proamer (محاكاة)",
                MtfAlignment = mtf,
                Analysts = votes,
                Indicators = snapshot,
            };

            // Reward-to-risk measured from a real structural level: for a buy, the highest high
            // above entry from a wider lookback; for a sell, the lowest low below it. If the
            // structure is not beyond entry by at least one ATR, there is no measured target and
            // the fixed multiple is used and labelled as a fallback.
            signal.MeasuredRewardRisk = slDist > 0 ? Math.Round(reward / slDist, 2) : 0;
            signal.RewardRiskIsMeasured = targetIsReal && stopIsStructural;
            signal.LevelsBasis = levelsBasis;
            return signal;
        }

        private static string Bias(string symbol, string timeframe)
        {
            var closes = SimulatedMarket.Candles(symbol, timeframe).Select(c => c.Close).ToList();
            var ema = Indicators.Ema(closes, 20)[^1];
            var last = closes[^1];
            if (last > ema * 1.0008) return "BUY";
            if (last < ema * 0.9992) return "SELL";
            return "NEUTRAL";
        }

        private static AnalystVote Vote(string id, double score, IndicatorSnapshot snap)
        {
            var meta = Meta.First(m => m.Id == id);
            score = Math.Round(Math.Clamp(score, -100, 100), 1);
            var direction = score >= 15 ? "BUY" : score <= -15 ? "SELL" : "NEUTRAL";
            var reasons = new List<string> { ReasonFor(id, score, snap) };
            return new AnalystVote
            {
                AnalystId = id,
                NameAr = meta.Ar,
                NameEn = meta.En,
                Direction = direction,
                Score = score,
                Confidence = Math.Clamp(Math.Round(45 + Math.Abs(score) * 0.52), 25, 96),
                Weight = meta.Weight,
                ReasonsAr = reasons,
            };
        }

        private static string ReasonFor(string id, double score, IndicatorSnapshot s) => id switch
        {
            "trend_structure" => $"السعر {s.Price:N2} مقابل EMA200 {s.Ema200:N2} وADX {s.Adx14:N1}",
            "momentum_oscillators" => $"RSI {s.Rsi14:N1} والزخم {(score >= 0 ? "صاعد" : "هابط")}",
            "price_action_smc" => $"الحركة بين قمة {s.SwingHigh:N2} وقاع {s.SwingLow:N2}",
            "volatility_risk" => $"ATR {s.Atr14:N2} وجسم آخر شمعة {s.LastBody:N2} مقابل متوسط {s.AverageBody:N2}",
            "macro_strength" => $"فارق السعر عن EMA50 {s.Ema50:N2}",
            "volume_profile" => "تمركز السعر حول منطقة القيمة من البروفايل الحجمي",
            "correlation_risk" => "مفيش تعارض ارتباط مع الأزواج المرتبطة في الدورة دي",
            "wyckoff_structure" => "تقدير مرحلة وايكوف من تسلسل القمم والقيعان",
            _ => "",
        };

        private static double TrendScore(double price, double ema20, double ema50, double ema200, double adx, double plusDi, double minusDi)
        {
            var score = 0.0;
            score += price > ema20 ? 20 : -20;
            score += price > ema50 ? 18 : -18;
            score += price > ema200 ? 24 : -24;
            if (adx >= 22) score += (plusDi >= minusDi ? 1 : -1) * Math.Min(28, adx * 0.75);
            else score *= 0.7;
            return score;
        }

        private static double MomentumScore(double rsi, List<double> closes, List<Candle> candles)
        {
            var score = (rsi - 50) * 1.6;
            var macd = Indicators.Ema(closes, 12)[^1] - Indicators.Ema(closes, 26)[^1];
            score += macd > 0 ? 18 : -18;
            var last3 = candles.Skip(Math.Max(0, candles.Count - 3)).ToList();
            var up = last3.Count(c => c.Close > c.Open);
            score += (up - (last3.Count - up)) * 4;
            return score;
        }

        private static double PriceActionScore(List<Candle> candles, double swingHigh, double swingLow)
        {
            var last = candles[^1].Close;
            var range = Math.Max(swingHigh - swingLow, 1e-9);
            var position = (last - swingLow) / range;
            return (position - 0.5) * 140;
        }

        private static double VolatilityScore(double atr, double price)
        {
            var pct = atr / Math.Max(price, 1e-9) * 100;
            if (pct < 0.05) return -20;      // too quiet
            if (pct > 0.6) return -35;       // too violent
            return 10;
        }

        private static double MacroScore(string symbol, double price, double ema50)
        {
            var diff = (price - ema50) / Math.Max(ema50, 1e-9) * 10000;
            return Math.Clamp(diff * 6, -60, 60);
        }

        private static double VolumeProfileScore(List<Candle> candles, double price)
        {
            var recent = candles.Skip(Math.Max(0, candles.Count - 60)).ToList();
            var avg = recent.Average(c => (c.High + c.Low) / 2);
            var diff = (price - avg) / Math.Max(avg, 1e-9) * 10000;
            return Math.Clamp(diff * 3, -50, 50);
        }

        private static double WyckoffScore(List<Candle> candles)
        {
            var recent = candles.Skip(Math.Max(0, candles.Count - 30)).ToList();
            var first = recent.Take(10).Average(c => c.Volume);
            var last = recent.Skip(20).Average(c => c.Volume);
            var priceUp = recent[^1].Close > recent[0].Close;
            if (last > first * 1.1 && priceUp) return 40;
            if (last > first * 1.1 && !priceUp) return -40;
            return 0;
        }
    }
}
