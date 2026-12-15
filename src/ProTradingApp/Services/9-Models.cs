using System;
using System.Collections.Generic;
using System.Globalization;

namespace ProTradingApp.Services
{
    public enum TradeState
    {
        Open,
        ClosedWin,
        ClosedLoss,
        ClosedFlat
    }

    public class Quote
    {
        public string Symbol { get; set; } = "";
        public double Bid { get; set; }
        public double Ask { get; set; }
        public double Mid { get; set; }
        public double ChangePct { get; set; }
        public int Digits { get; set; } = 5;
        public string Display => Symbol == "XAUUSD" ? "الدهب XAU/USD" : Symbol;
    }

    public class Position
    {
        public string Id { get; set; } = "";
        public string Symbol { get; set; } = "";
        public string Direction { get; set; } = "";
        public double Volume { get; set; }
        public double EntryPrice { get; set; }
        public double CurrentPrice { get; set; }
        public double StopLoss { get; set; }
        public double TakeProfit { get; set; }
        public long OpenedAt { get; set; }
        public double PnlUsd { get; set; }
        public double PnlPips { get; set; }
        public double Confidence { get; set; }
        public string Timeframe { get; set; } = "H1";
        public string Source { get; set; } = "MANUAL";
        public bool TrailingStop { get; set; }

        public string DirectionAr => Direction == "BUY" ? "شراء" : "بيع";
        public string DirectionColor => Direction == "BUY" ? "#12B886" : "#F0424F";
        public string PnlText => PnlUsd >= 0
            ? "+$" + PnlUsd.ToString("N2", CultureInfo.InvariantCulture)
            : "-$" + Math.Abs(PnlUsd).ToString("N2", CultureInfo.InvariantCulture);
        public string PnlColor => PnlUsd >= 0 ? "#12B886" : "#F0424F";
        public string OpenedText => OpenedAt > 0
            ? DateTimeOffset.FromUnixTimeSeconds(OpenedAt).ToLocalTime().ToString("dd/MM HH:mm")
            : "-";
        public string EntryText => EntryPrice.ToString("N" + Math.Min(5, DigitsFor(Symbol)), CultureInfo.InvariantCulture);
        public string CurrentText => CurrentPrice.ToString("N" + Math.Min(5, DigitsFor(Symbol)), CultureInfo.InvariantCulture);
        public string SlText => StopLoss > 0 ? StopLoss.ToString("N" + Math.Min(5, DigitsFor(Symbol)), CultureInfo.InvariantCulture) : "-";
        public string TpText => TakeProfit > 0 ? TakeProfit.ToString("N" + Math.Min(5, DigitsFor(Symbol)), CultureInfo.InvariantCulture) : "-";

        internal static int DigitsFor(string symbol) => symbol == "XAUUSD" ? 2 : symbol.Contains("JPY") ? 3 : 5;
    }

    public class ClosedTrade
    {
        public string Id { get; set; } = "";
        public string Symbol { get; set; } = "";
        public string Direction { get; set; } = "";
        public double Volume { get; set; }
        public double EntryPrice { get; set; }
        public double ExitPrice { get; set; }
        public long OpenedAt { get; set; }
        public long ClosedAt { get; set; }
        public double PnlUsd { get; set; }
        public double PnlPips { get; set; }
        public string CloseReason { get; set; } = "";
        public string Timeframe { get; set; } = "H1";
        public string Source { get; set; } = "MANUAL";

        public TradeState State => PnlUsd > 0 ? TradeState.ClosedWin : PnlUsd < 0 ? TradeState.ClosedLoss : TradeState.ClosedFlat;
        public string StateAr => State == TradeState.ClosedWin ? "مكسب" : State == TradeState.ClosedLoss ? "خسارة" : "متعادلة";
        public string StateColor => State == TradeState.ClosedWin ? "#12B886" : State == TradeState.ClosedLoss ? "#F0424F" : "#7C889C";
        public string DirectionAr => Direction == "BUY" ? "شراء" : "بيع";
        public string DirectionColor => Direction == "BUY" ? "#12B886" : "#F0424F";
        public string PnlText => PnlUsd >= 0
            ? "+$" + PnlUsd.ToString("N2", CultureInfo.InvariantCulture)
            : "-$" + Math.Abs(PnlUsd).ToString("N2", CultureInfo.InvariantCulture);
        public string PnlColor => PnlUsd >= 0 ? "#12B886" : "#F0424F";
        public string ClosedText => ClosedAt > 0
            ? DateTimeOffset.FromUnixTimeSeconds(ClosedAt).ToLocalTime().ToString("dd/MM HH:mm")
            : "-";
        public string DurationText
        {
            get
            {
                if (OpenedAt <= 0 || ClosedAt <= 0) return "-";
                var span = TimeSpan.FromSeconds(Math.Max(0, ClosedAt - OpenedAt));
                if (span.TotalHours >= 1) return $"{(int)span.TotalHours}س {span.Minutes}د";
                return $"{span.Minutes}د";
            }
        }
        public string EntryText => EntryPrice.ToString("N" + Math.Min(5, Position.DigitsFor(Symbol)), CultureInfo.InvariantCulture);
        public string ExitText => ExitPrice.ToString("N" + Math.Min(5, Position.DigitsFor(Symbol)), CultureInfo.InvariantCulture);
    }

    public class AccountSummary
    {
        public double Balance { get; set; }
        public double Equity { get; set; }
        public double FloatingPnl { get; set; }
        public double MarginUsed { get; set; }
        public double FreeMargin { get; set; }
        public double Leverage { get; set; } = 100;
        public int TotalTrades { get; set; }
        public int WinningTrades { get; set; }
        public int LosingTrades { get; set; }
        public double GrossProfit { get; set; }
        public double GrossLoss { get; set; }
        public string Mode { get; set; } = "PAPER";
        public string BrokerLabel { get; set; } = "Paper";

        public double WinRate => TotalTrades > 0 ? (double)WinningTrades / TotalTrades * 100 : 0;
    }

    public class AnalystVote
    {
        public string AnalystId { get; set; } = "";
        public string NameAr { get; set; } = "";
        public string NameEn { get; set; } = "";
        public string Direction { get; set; } = "NEUTRAL";
        public double Score { get; set; }
        public double Confidence { get; set; }
        public double Weight { get; set; }
        public List<string> ReasonsAr { get; set; } = new();
        public List<string> ReasonsEn { get; set; } = new();

        public string DirectionAr => Direction == "BUY" ? "شراء" : Direction == "SELL" ? "بيع" : "محايد";
        public string DirectionColor => Direction == "BUY" ? "#12B886" : Direction == "SELL" ? "#F0424F" : "#7C889C";
        public string WeightText => Math.Round(Weight * 100) + "%";
        public string WeightAndContribution =>
            $"وزن {Math.Round(Weight * 100)}% · مساهمة {(Score * Weight >= 0 ? "+" : "")}{(Score * Weight).ToString("N1", CultureInfo.InvariantCulture)}";
        public string ScoreText => (Score >= 0 ? "+" : "") + Score.ToString("N0", CultureInfo.InvariantCulture);
        public string ConfidenceText => Math.Round(Confidence) + "%";
        public string Reason => ReasonsAr.Count > 0 ? ReasonsAr[0] : (ReasonsEn.Count > 0 ? ReasonsEn[0] : "");
        public double ScoreBarWidth => Math.Min(100, Math.Abs(Score));
        public string BarColor => Score >= 0 ? "#12B886" : "#F0424F";
    }

    /// <summary>
    /// The indicator snapshot the engine returns with every signal. Rules read these numbers;
    /// when a value is absent the rule reports that it was not applied rather than guessing.
    /// </summary>
    public class IndicatorSnapshot
    {
        public double Price { get; set; }
        public double Ema20 { get; set; }
        public double Ema50 { get; set; }
        public double Ema200 { get; set; }
        public double Atr14 { get; set; }
        public double Adx14 { get; set; }
        public double Rsi14 { get; set; }
        public double LastBody { get; set; }
        public double AverageBody { get; set; }
        public double SwingHigh { get; set; }
        public double SwingLow { get; set; }
    }

    public class Signal
    {
        public string Symbol { get; set; } = "";
        public string Timeframe { get; set; } = "H1";
        public string Direction { get; set; } = "NEUTRAL";
        public string Strength { get; set; } = "NEUTRAL";
        public double Confidence { get; set; }
        public double WinProbability { get; set; }
        public double CompositeScore { get; set; }
        public double EntryPrice { get; set; }
        public double StopLoss { get; set; }
        public double TakeProfit1 { get; set; }
        public double TakeProfit2 { get; set; }
        public double TakeProfit3 { get; set; }
        public double RiskReward { get; set; }
        public double SlPips { get; set; }
        public double SuggestedLot { get; set; }
        public long GeneratedAt { get; set; }
        public string DataSource { get; set; } = "";
        public Dictionary<string, string> MtfAlignment { get; set; } = new();
        public List<AnalystVote> Analysts { get; set; } = new();
        public IndicatorSnapshot? Indicators { get; set; }
        public double MeasuredRewardRisk { get; set; }
        public bool RewardRiskIsMeasured { get; set; }
        public string LevelsBasis { get; set; } = "";

        public string DirectionAr => Direction == "BUY" ? "شراء" : Direction == "SELL" ? "بيع" : "محايد";
        public string DirectionColor => Direction == "BUY" ? "#12B886" : Direction == "SELL" ? "#F0424F" : "#7C889C";
        public string ConfidenceText => Math.Round(Confidence) + "%";
        public string GeneratedText => GeneratedAt > 0
            ? DateTimeOffset.FromUnixTimeSeconds(GeneratedAt).ToLocalTime().ToString("HH:mm:ss")
            : "-";
        public string RrText => RiskReward.ToString("N2", CultureInfo.InvariantCulture) + " : 1";
        public string LotText => SuggestedLot.ToString("N2", CultureInfo.InvariantCulture);
        public int BuyVotes => Analysts.FindAll(a => a.Direction == "BUY").Count;
        public int SellVotes => Analysts.FindAll(a => a.Direction == "SELL").Count;
        public int NeutralVotes => Analysts.FindAll(a => a.Direction == "NEUTRAL").Count;
        // Explicit labels so the counts cannot be misread in either text direction, and the
        // weighted total is what decides the direction, not the head count.
        public string VoteSummary => $"شراء {BuyVotes} · محايد {NeutralVotes} · بيع {SellVotes}";
        public string VoteBasis => "الاتجاه بيتحدد من المجموع الموزون بالأوزان، مش من عدد الأصوات";
        public string MtfSummary => MtfAlignment.Count == 0 ? "-" :
            $"M15 {DirAr(MtfAlignment.GetValueOrDefault("M15"))} · H1 {DirAr(MtfAlignment.GetValueOrDefault("H1"))} · H4 {DirAr(MtfAlignment.GetValueOrDefault("H4"))}";
        private static string DirAr(string d) => d == "BUY" ? "شراء" : d == "SELL" ? "بيع" : "محايد";
    }

    public class BotConfig
    {
        public bool Enabled { get; set; }
        public double MinConfidence { get; set; }
        public double MinRr { get; set; }
        public double RiskPct { get; set; }
        public string Timeframe { get; set; } = "H1";
        public int MaxOpenPositions { get; set; }
    }

    public class HealthInfo
    {
        public bool Ok { get; set; }
        public string App { get; set; } = "";
        public string TradingMode { get; set; } = "";
        public List<string> Symbols { get; set; } = new();
        public bool Reachable { get; set; }
    }

    public class TradeEvent
    {
        public TradeState State { get; set; }
        public ClosedTrade Trade { get; set; } = new();
        public Position? Position { get; set; }
        public DateTime At { get; set; } = DateTime.Now;
    }
}
