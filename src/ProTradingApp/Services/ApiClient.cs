using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace ProTradingApp.Services
{
    /// <summary>
    /// Read-only client for the local trading server that the shell already hosts.
    /// Every call here is a GET. Nothing in this class places, closes or modifies a trade,
    /// and nothing leaves 127.0.0.1.
    /// </summary>
    public class ApiClient
    {
        private readonly HttpClient _http;
        private readonly Func<int> _portProvider;

        public ApiClient(Func<int> portProvider)
        {
            _portProvider = portProvider;
            _http = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
        }

        private string Base => $"http://127.0.0.1:{_portProvider()}";

        private async Task<JsonDocument?> GetJsonAsync(string path, CancellationToken ct = default)
        {
            try
            {
                using var resp = await _http.GetAsync(Base + path, ct).ConfigureAwait(false);
                if (!resp.IsSuccessStatusCode) return null;
                var body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(body)) return null;
                return JsonDocument.Parse(body);
            }
            catch
            {
                return null;
            }
        }

        public async Task<HealthInfo> GetHealthAsync(CancellationToken ct = default)
        {
            var doc = await GetJsonAsync("/api/health", ct).ConfigureAwait(false);
            if (doc == null) return new HealthInfo { Reachable = false };
            using (doc)
            {
                var root = doc.RootElement;
                var health = new HealthInfo
                {
                    Reachable = true,
                    Ok = Bool(root, "ok"),
                    App = Str(root, "app"),
                    TradingMode = Str(root, "tradingMode"),
                };
                if (root.TryGetProperty("symbols", out var syms) && syms.ValueKind == JsonValueKind.Array)
                    foreach (var s in syms.EnumerateArray())
                        if (s.ValueKind == JsonValueKind.String) health.Symbols.Add(s.GetString() ?? "");
                return health;
            }
        }

        public async Task<List<Quote>> GetQuotesAsync(CancellationToken ct = default)
        {
            var list = new List<Quote>();
            var doc = await GetJsonAsync("/api/market/quotes", ct).ConfigureAwait(false);
            if (doc == null) return list;
            using (doc)
            {
                if (!doc.RootElement.TryGetProperty("quotes", out var arr) || arr.ValueKind != JsonValueKind.Array)
                    return list;
                foreach (var q in arr.EnumerateArray())
                {
                    var quote = new Quote
                    {
                        Symbol = Str(q, "symbol"),
                        Bid = Num(q, "bid"),
                        Ask = Num(q, "ask"),
                        Mid = Num(q, "mid"),
                        ChangePct = Num(q, "changePct"),
                        Digits = (int)(Num(q, "digits") is var d && d > 0 ? d : 5),
                    };
                    if (quote.Mid <= 0) quote.Mid = (quote.Bid + quote.Ask) / 2;
                    if (!string.IsNullOrEmpty(quote.Symbol)) list.Add(quote);
                }
            }
            return list;
        }

        public async Task<List<Position>> GetPositionsAsync(CancellationToken ct = default)
        {
            var list = new List<Position>();
            var doc = await GetJsonAsync("/api/broker/positions", ct).ConfigureAwait(false);
            if (doc == null) return list;
            using (doc)
            {
                if (!doc.RootElement.TryGetProperty("positions", out var arr) || arr.ValueKind != JsonValueKind.Array)
                    return list;
                foreach (var p in arr.EnumerateArray())
                {
                    list.Add(new Position
                    {
                        Id = Str(p, "id"),
                        Symbol = Str(p, "symbol"),
                        Direction = Str(p, "direction"),
                        Volume = Num(p, "volume"),
                        EntryPrice = Num(p, "entryPrice"),
                        CurrentPrice = Num(p, "currentPrice"),
                        StopLoss = Num(p, "stopLoss"),
                        TakeProfit = Num(p, "takeProfit"),
                        OpenedAt = (long)Num(p, "openedAt"),
                        PnlUsd = Num(p, "pnlUsd"),
                        PnlPips = Num(p, "pnlPips"),
                        Confidence = Num(p, "confidence"),
                        Timeframe = StrOr(p, "timeframe", "H1"),
                        Source = StrOr(p, "source", "MANUAL"),
                        TrailingStop = Bool(p, "trailingStop"),
                    });
                }
            }
            return list;
        }

        public async Task<List<ClosedTrade>> GetHistoryAsync(CancellationToken ct = default)
        {
            var list = new List<ClosedTrade>();
            var doc = await GetJsonAsync("/api/broker/history", ct).ConfigureAwait(false);
            if (doc == null) return list;
            using (doc)
            {
                if (!doc.RootElement.TryGetProperty("history", out var arr) || arr.ValueKind != JsonValueKind.Array)
                    return list;
                foreach (var t in arr.EnumerateArray())
                {
                    list.Add(new ClosedTrade
                    {
                        Id = Str(t, "id"),
                        Symbol = Str(t, "symbol"),
                        Direction = Str(t, "direction"),
                        Volume = Num(t, "volume"),
                        EntryPrice = Num(t, "entryPrice"),
                        ExitPrice = Num(t, "exitPrice"),
                        OpenedAt = (long)Num(t, "openedAt"),
                        ClosedAt = (long)Num(t, "closedAt"),
                        PnlUsd = Num(t, "pnlUsd"),
                        PnlPips = Num(t, "pnlPips"),
                        CloseReason = Str(t, "closeReason"),
                        Timeframe = StrOr(t, "timeframe", "H1"),
                        Source = StrOr(t, "source", "MANUAL"),
                    });
                }
            }
            return list;
        }

        public async Task<AccountSummary> GetAccountAsync(string fallbackMode = "PAPER", CancellationToken ct = default)
        {
            var summary = new AccountSummary { Mode = fallbackMode };
            var doc = await GetJsonAsync("/api/broker/account", ct).ConfigureAwait(false);
            if (doc == null) return summary;
            using (doc)
            {
                if (!doc.RootElement.TryGetProperty("account", out var a) || a.ValueKind != JsonValueKind.Object)
                    return summary;
                summary.Balance = Num(a, "balance");
                summary.Equity = Num(a, "equity");
                summary.FloatingPnl = Num(a, "floatingPnl");
                summary.MarginUsed = Num(a, "marginUsed");
                summary.FreeMargin = Num(a, "freeMargin");
                var lev = Num(a, "leverage");
                if (lev > 0) summary.Leverage = lev;
                summary.TotalTrades = (int)Num(a, "totalTrades");
                summary.WinningTrades = (int)Num(a, "winningTrades");
                summary.LosingTrades = (int)Num(a, "losingTrades");
                summary.GrossProfit = Num(a, "grossProfit");
                summary.GrossLoss = Num(a, "grossLoss");
                summary.BrokerLabel = StrOr(a, "realBrokerLabel", StrOr(a, "label", "Paper"));
                var mode = Str(a, "mode");
                if (!string.IsNullOrEmpty(mode)) summary.Mode = mode;
            }
            return summary;
        }

        public async Task<string> GetModeAsync(CancellationToken ct = default)
        {
            var doc = await GetJsonAsync("/api/broker/mode", ct).ConfigureAwait(false);
            if (doc == null) return "";
            using (doc)
            {
                return Str(doc.RootElement, "mode");
            }
        }

        public async Task<BotConfig?> GetBotConfigAsync(CancellationToken ct = default)
        {
            var doc = await GetJsonAsync("/api/bot/config", ct).ConfigureAwait(false);
            if (doc == null) return null;
            using (doc)
            {
                var root = doc.RootElement;
                if (root.TryGetProperty("config", out var c) && c.ValueKind == JsonValueKind.Object) root = c;
                return new BotConfig
                {
                    Enabled = Bool(root, "enabled"),
                    MinConfidence = Num(root, "minConfidence"),
                    MinRr = Num(root, "minRr"),
                    RiskPct = Num(root, "riskPct"),
                    Timeframe = StrOr(root, "timeframe", "H1"),
                    MaxOpenPositions = (int)Num(root, "maxOpenPositions"),
                };
            }
        }

        /// <summary>The app's own multi-analyst engine, per instrument and timeframe.</summary>
        public async Task<Signal?> GetSignalAsync(string symbol, string timeframe, CancellationToken ct = default)
        {
            var doc = await GetJsonAsync($"/api/analysis/pair?symbol={Uri.EscapeDataString(symbol)}&tf={Uri.EscapeDataString(timeframe)}", ct).ConfigureAwait(false);
            if (doc == null) return null;
            using (doc)
            {
                if (!doc.RootElement.TryGetProperty("signal", out var s) || s.ValueKind != JsonValueKind.Object)
                    return null;
                var signal = new Signal
                {
                    Symbol = Str(s, "symbol"),
                    Timeframe = StrOr(s, "timeframe", timeframe),
                    Direction = StrOr(s, "direction", "NEUTRAL"),
                    Strength = StrOr(s, "strength", "NEUTRAL"),
                    Confidence = Num(s, "confidence"),
                    WinProbability = Num(s, "winProbability"),
                    CompositeScore = Num(s, "compositeScore"),
                    EntryPrice = Num(s, "entryPrice"),
                    StopLoss = Num(s, "stopLoss"),
                    TakeProfit1 = Num(s, "takeProfit1"),
                    TakeProfit2 = Num(s, "takeProfit2"),
                    TakeProfit3 = Num(s, "takeProfit3"),
                    RiskReward = Num(s, "riskReward"),
                    SlPips = Num(s, "slPips"),
                    SuggestedLot = Num(s, "suggestedLot"),
                    GeneratedAt = (long)Num(s, "generatedAt"),
                    DataSource = Str(s, "dataSource"),
                };
                if (s.TryGetProperty("mtfAlignment", out var mtf) && mtf.ValueKind == JsonValueKind.Object)
                    foreach (var prop in mtf.EnumerateObject())
                        if (prop.Value.ValueKind == JsonValueKind.String)
                            signal.MtfAlignment[prop.Name] = prop.Value.GetString() ?? "NEUTRAL";
                if (s.TryGetProperty("analysts", out var analysts) && analysts.ValueKind == JsonValueKind.Array)
                    foreach (var a in analysts.EnumerateArray())
                    {
                        var vote = new AnalystVote
                        {
                            AnalystId = Str(a, "analystId"),
                            NameAr = Str(a, "nameAr"),
                            NameEn = Str(a, "nameEn"),
                            Direction = StrOr(a, "direction", "NEUTRAL"),
                            Score = Num(a, "score"),
                            Confidence = Num(a, "confidence"),
                            Weight = Num(a, "weight"),
                        };
                        ReadStringArray(a, "reasonsAr", vote.ReasonsAr);
                        ReadStringArray(a, "reasonsEn", vote.ReasonsEn);
                        signal.Analysts.Add(vote);
                    }
                return signal;
            }
        }

        public async Task<List<Signal>> ScanAsync(string timeframe, CancellationToken ct = default)
        {
            var list = new List<Signal>();
            var doc = await GetJsonAsync($"/api/analysis/scanner?tf={Uri.EscapeDataString(timeframe)}", ct).ConfigureAwait(false);
            if (doc == null) return list;
            using (doc)
            {
                if (!doc.RootElement.TryGetProperty("signals", out var arr) || arr.ValueKind != JsonValueKind.Array)
                    return list;
                foreach (var s in arr.EnumerateArray())
                {
                    list.Add(new Signal
                    {
                        Symbol = Str(s, "symbol"),
                        Timeframe = StrOr(s, "timeframe", timeframe),
                        Direction = StrOr(s, "direction", "NEUTRAL"),
                        Strength = StrOr(s, "strength", "NEUTRAL"),
                        Confidence = Num(s, "confidence"),
                        CompositeScore = Num(s, "compositeScore"),
                        EntryPrice = Num(s, "entryPrice"),
                        StopLoss = Num(s, "stopLoss"),
                        TakeProfit1 = Num(s, "takeProfit1"),
                        TakeProfit2 = Num(s, "takeProfit2"),
                        RiskReward = Num(s, "riskReward"),
                        GeneratedAt = (long)Num(s, "generatedAt"),
                    });
                }
            }
            return list;
        }

        private static void ReadStringArray(JsonElement parent, string name, List<string> target)
        {
            if (!parent.TryGetProperty(name, out var arr) || arr.ValueKind != JsonValueKind.Array) return;
            foreach (var item in arr.EnumerateArray())
                if (item.ValueKind == JsonValueKind.String) target.Add(item.GetString() ?? "");
        }

        private static string Str(JsonElement e, string name)
        {
            if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(name, out var v)) return "";
            return v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : v.ValueKind == JsonValueKind.Number ? v.ToString() : "";
        }

        private static string StrOr(JsonElement e, string name, string fallback)
        {
            var s = Str(e, name);
            return string.IsNullOrEmpty(s) ? fallback : s;
        }

        private static bool Bool(JsonElement e, string name)
        {
            if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(name, out var v)) return false;
            return v.ValueKind == JsonValueKind.True || (v.ValueKind == JsonValueKind.String && bool.TryParse(v.GetString(), out var b) && b);
        }

        private static double Num(JsonElement e, string name)
        {
            if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(name, out var v)) return 0;
            switch (v.ValueKind)
            {
                case JsonValueKind.Number:
                    return v.TryGetDouble(out var d) ? d : 0;
                case JsonValueKind.String:
                    return double.TryParse(v.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var p) ? p : 0;
                default:
                    return 0;
            }
        }
    }
}
