using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ProTradingApp.Services.Engine
{
    public class Candle
    {
        public long Time { get; set; }
        public double Open { get; set; }
        public double High { get; set; }
        public double Low { get; set; }
        public double Close { get; set; }
        public double Volume { get; set; }
    }

    public class PairSpec
    {
        public string Symbol { get; set; } = "";
        public string Base { get; set; } = "";
        public string Quote { get; set; } = "";
        public int Digits { get; set; } = 5;
        public double PipSize { get; set; } = 0.0001;
        public double ContractSize { get; set; } = 100000;
        public double StartPrice { get; set; }
    }

    /// <summary>
    /// Indicator maths. Standard formulas, not copies of the old engine: EMA is the usual
    /// smoothing, RSI the Wilder average, ATR the Wilder true range, ADX the Wilder DMI.
    /// </summary>
    public static class Indicators
    {
        public static List<double> Ema(List<double> values, int period)
        {
            var result = new List<double>(values.Count);
            if (values.Count == 0) return result;
            var k = 2.0 / (period + 1);
            var ema = values[0];
            foreach (var v in values)
            {
                ema = v * k + ema * (1 - k);
                result.Add(ema);
            }
            return result;
        }

        /// <summary>Wilder RSI series. The scalar value the engine uses is the last element.</summary>
        public static List<double> RsiSeries(List<Candle> candles, int period = 14)
        {
            var result = new List<double>(candles.Count);
            if (candles.Count == 0) return result;
            double avgGain = 0, avgLoss = 0;
            for (int i = 0; i < candles.Count; i++)
            {
                if (i == 0) { result.Add(50); continue; }
                var change = candles[i].Close - candles[i - 1].Close;
                var gain = change > 0 ? change : 0;
                var loss = change < 0 ? -change : 0;
                if (i <= period)
                {
                    avgGain += gain / period;
                    avgLoss += loss / period;
                    result.Add(i == period ? RsiFrom(avgGain, avgLoss) : 50);
                }
                else
                {
                    avgGain = (avgGain * (period - 1) + gain) / period;
                    avgLoss = (avgLoss * (period - 1) + loss) / period;
                    result.Add(RsiFrom(avgGain, avgLoss));
                }
            }
            return result;
        }

        private static double RsiFrom(double avgGain, double avgLoss) =>
            avgLoss <= 0 ? 100 : 100 - 100 / (1 + avgGain / avgLoss);

        public static double Rsi(List<Candle> candles, int period = 14) => RsiSeries(candles, period)[^1];

        public static double Atr(List<Candle> candles, int period = 14)
        {
            if (candles.Count < 2) return 0;
            var start = Math.Max(1, candles.Count - period);
            double sum = 0;
            var n = 0;
            for (int i = start; i < candles.Count; i++)
            {
                var tr = Math.Max(candles[i].High - candles[i].Low,
                    Math.Max(Math.Abs(candles[i].High - candles[i - 1].Close), Math.Abs(candles[i].Low - candles[i - 1].Close)));
                sum += tr;
                n++;
            }
            return n == 0 ? 0 : sum / n;
        }

        /// <summary>Wilder DMI/ADX series. The scalar tuple the engine uses is the last element.</summary>
        public static List<(double Adx, double PlusDi, double MinusDi)> AdxSeries(List<Candle> candles, int period = 14)
        {
            var result = new List<(double, double, double)>(candles.Count);
            if (candles.Count == 0) return result;
            double trS = 0, plusS = 0, minusS = 0, adx = 0;
            var dxSeeds = new List<double>();
            for (int i = 0; i < candles.Count; i++)
            {
                if (i == 0) { result.Add((0, 0, 0)); continue; }
                var up = candles[i].High - candles[i - 1].High;
                var down = candles[i - 1].Low - candles[i].Low;
                var plusDm = up > down && up > 0 ? up : 0;
                var minusDm = down > up && down > 0 ? down : 0;
                var tr = Math.Max(candles[i].High - candles[i].Low,
                    Math.Max(Math.Abs(candles[i].High - candles[i - 1].Close), Math.Abs(candles[i].Low - candles[i - 1].Close)));

                if (i <= period)
                {
                    trS += tr; plusS += plusDm; minusS += minusDm;
                }
                else
                {
                    trS = trS - trS / period + tr;
                    plusS = plusS - plusS / period + plusDm;
                    minusS = minusS - minusS / period + minusDm;
                }
                if (trS <= 0) { result.Add((adx, 0, 0)); continue; }
                var plusDi = 100 * plusS / trS;
                var minusDi = 100 * minusS / trS;
                var dx = plusDi + minusDi == 0 ? 0 : 100 * Math.Abs(plusDi - minusDi) / (plusDi + minusDi);
                if (i <= period) { result.Add((0, plusDi, minusDi)); continue; }
                if (i <= period * 2)
                {
                    dxSeeds.Add(dx);
                    adx = dxSeeds.Average();
                }
                else
                {
                    adx = (adx * (period - 1) + dx) / period;
                }
                result.Add((adx, plusDi, minusDi));
            }
            return result;
        }

        public static (double Adx, double PlusDi, double MinusDi) Adx(List<Candle> candles, int period = 14) =>
            AdxSeries(candles, period)[^1];

        /// <summary>MACD line (EMA fast - EMA slow) and its EMA signal line, one value per candle.</summary>
        public static (List<double> Macd, List<double> Signal) MacdSeries(List<Candle> candles, int fast = 12, int slow = 26, int signal = 9)
        {
            var closes = candles.Select(c => c.Close).ToList();
            var emaFast = Ema(closes, fast);
            var emaSlow = Ema(closes, slow);
            var macd = emaFast.Zip(emaSlow, (f, sl) => f - sl).ToList();
            return (macd, Ema(macd, signal));
        }

        public static (double High, double Low) Swing(List<Candle> candles, int lookback = 20)
        {
            var slice = candles.Skip(Math.Max(0, candles.Count - lookback)).ToList();
            if (slice.Count == 0) return (0, 0);
            return (slice.Max(c => c.High), slice.Min(c => c.Low));
        }
    }

    /// <summary>
    /// Deterministic simulated market data. Same seed and same symbol always produce the same
    /// series, so an engine run on the same input set is reproducible.
    /// </summary>
    public static class SimulatedMarket
    {
        public static readonly PairSpec[] Specs =
        {
            new() { Symbol = "XAUUSD", Base = "XAU", Quote = "USD", Digits = 2, PipSize = 0.1, ContractSize = 100, StartPrice = 2341.20 },
            new() { Symbol = "EURUSD", Base = "EUR", Quote = "USD", Digits = 5, PipSize = 0.0001, ContractSize = 100000, StartPrice = 1.08420 },
            new() { Symbol = "GBPUSD", Base = "GBP", Quote = "USD", Digits = 5, PipSize = 0.0001, ContractSize = 100000, StartPrice = 1.26848 },
            new() { Symbol = "USDJPY", Base = "USD", Quote = "JPY", Digits = 3, PipSize = 0.01, ContractSize = 100000, StartPrice = 151.849 },
            new() { Symbol = "USDCHF", Base = "USD", Quote = "CHF", Digits = 5, PipSize = 0.0001, ContractSize = 100000, StartPrice = 0.88428 },
            new() { Symbol = "AUDUSD", Base = "AUD", Quote = "USD", Digits = 5, PipSize = 0.0001, ContractSize = 100000, StartPrice = 0.65916 },
            new() { Symbol = "USDCAD", Base = "USD", Quote = "CAD", Digits = 5, PipSize = 0.0001, ContractSize = 100000, StartPrice = 1.35876 },
            new() { Symbol = "EURJPY", Base = "EUR", Quote = "JPY", Digits = 3, PipSize = 0.01, ContractSize = 100000, StartPrice = 164.649 },
            new() { Symbol = "GBPJPY", Base = "GBP", Quote = "JPY", Digits = 3, PipSize = 0.01, ContractSize = 100000, StartPrice = 192.622 },
        };

        public static PairSpec Spec(string symbol) =>
            Specs.FirstOrDefault(s => s.Symbol == symbol) ?? Specs[1];

        /// <summary>Deterministic series: the seed is derived from symbol and timeframe only.</summary>
        public static List<Candle> Candles(string symbol, string timeframe, int count = 220)
        {
            var spec = Spec(symbol);
            var seed = 17;
            foreach (var ch in symbol + timeframe) seed = seed * 31 + ch;
            var rnd = new Random(seed);
            var stepSeconds = timeframe switch { "M5" => 300, "M15" => 900, "H1" => 3600, "H4" => 14400, _ => 3600 };
            var volatility = spec.StartPrice * (spec.Symbol == "XAUUSD" ? 0.0018 : 0.0009);
            var price = spec.StartPrice * (0.985 + rnd.NextDouble() * 0.03);
            var now = 1765752000L;
            var candles = new List<Candle>(count);
            var drift = (rnd.NextDouble() - 0.45) * volatility * 0.22;
            for (int i = 0; i < count; i++)
            {
                var open = price;
                var move = drift + (rnd.NextDouble() - 0.5) * volatility * 2;
                var close = open + move;
                var high = Math.Max(open, close) + rnd.NextDouble() * volatility * 0.6;
                var low = Math.Min(open, close) - rnd.NextDouble() * volatility * 0.6;
                candles.Add(new Candle
                {
                    Time = now - (count - i) * stepSeconds,
                    Open = Round(open, spec.Digits),
                    High = Round(high, spec.Digits),
                    Low = Round(low, spec.Digits),
                    Close = Round(close, spec.Digits),
                    Volume = 500 + rnd.Next(0, 1500),
                });
                price = close;
            }
            return candles;
        }

        public static double Round(double v, int digits) => Math.Round(v, digits);
    }
}
