using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ProTradingApp.Services
{
    public class Snapshot
    {
        public List<Position> Positions { get; set; } = new();
        public List<ClosedTrade> History { get; set; } = new();
        public AccountSummary Account { get; set; } = new();
        public List<Quote> Quotes { get; set; } = new();
        public HealthInfo Health { get; set; } = new();
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
        public bool Demo { get; set; }
    }

    /// <summary>
    /// Polls the local server (or the scripted demo feed) and turns the difference between two
    /// snapshots into trade events: a position that appears was opened, a position that moves to
    /// history was closed at profit or at loss. Read-only: it never posts an order.
    /// </summary>
    public class TradeMonitor
    {
        private readonly ApiClient _api;
        private readonly MockFeed? _mock;
        private readonly HashSet<string> _knownPositions = new();
        private readonly HashSet<string> _knownClosed = new();
        private readonly object _gate = new();
        private Timer? _timer;
        private bool _polling;
        private bool _seeded;

        public bool Demo { get; }
        public Snapshot Latest { get; private set; } = new();

        public event Action<Snapshot>? Updated;
        public event Action<TradeEvent>? TradeOpened;
        public event Action<TradeEvent>? TradeClosed;

        public TradeMonitor(ApiClient api, bool demo)
        {
            _api = api;
            Demo = demo;
            _mock = demo ? new MockFeed() : null;
        }

        public void Start(int intervalSeconds = 4)
        {
            _timer = new Timer(async _ => await PollAsync().ConfigureAwait(false), null, 400, intervalSeconds * 1000);
        }

        public void Stop() => _timer?.Dispose();

        public async Task PollAsync()
        {
            lock (_gate)
            {
                if (_polling) return;
                _polling = true;
            }
            try
            {
                Snapshot snap;
                if (Demo)
                {
                    _mock!.Tick();
                    var account = MockData.Account();
                    var positions = _mock.Positions;
                    account.FloatingPnl = Math.Round(positions.Sum(p => p.PnlUsd), 2);
                    account.Equity = Math.Round(account.Balance + account.FloatingPnl, 2);
                    snap = new Snapshot
                    {
                        Positions = positions,
                        History = _mock.History,
                        Account = account,
                        Quotes = MockData.Quotes(),
                        Health = new HealthInfo { Ok = true, Reachable = true, App = "Proamer (وضع التصميم)", TradingMode = "PAPER" },
                        Demo = true,
                    };
                }
                else
                {
                    var health = await _api.GetHealthAsync().ConfigureAwait(false);
                    var positions = await _api.GetPositionsAsync().ConfigureAwait(false);
                    var history = await _api.GetHistoryAsync().ConfigureAwait(false);
                    var account = await _api.GetAccountAsync().ConfigureAwait(false);
                    var quotes = await _api.GetQuotesAsync().ConfigureAwait(false);
                    snap = new Snapshot
                    {
                        Positions = positions,
                        History = history,
                        Account = account,
                        Quotes = quotes.Count > 0 ? quotes : Latest.Quotes,
                        Health = health,
                        Demo = false,
                    };
                }
                snap.UpdatedAt = DateTime.Now;
                Diff(snap);
                Latest = snap;
                Updated?.Invoke(snap);
            }
            finally
            {
                lock (_gate) _polling = false;
            }
        }

        private void Diff(Snapshot snap)
        {
            var openIds = new HashSet<string>(snap.Positions.Select(p => p.Id));

            if (!_seeded)
            {
                foreach (var id in openIds) _knownPositions.Add(id);
                foreach (var t in snap.History) _knownClosed.Add(t.Id);
                _seeded = true;
                return;
            }

            foreach (var pos in snap.Positions)
            {
                if (_knownPositions.Add(pos.Id))
                    TradeOpened?.Invoke(new TradeEvent { State = TradeState.Open, Position = pos });
            }

            _knownPositions.RemoveWhere(id => !openIds.Contains(id));

            foreach (var trade in snap.History)
            {
                if (_knownClosed.Add(trade.Id))
                    TradeClosed?.Invoke(new TradeEvent { State = trade.State, Trade = trade });
            }
        }

        public Task<Signal?> GetSignalAsync(string symbol, string timeframe)
        {
            if (Demo) return Task.FromResult<Signal?>(MockData.Signal(symbol, timeframe));
            return _api.GetSignalAsync(symbol, timeframe);
        }

        public Task<List<Signal>> ScanAsync(string timeframe)
        {
            if (Demo) return Task.FromResult(MockData.Scan(timeframe));
            return _api.ScanAsync(timeframe);
        }
    }
}
