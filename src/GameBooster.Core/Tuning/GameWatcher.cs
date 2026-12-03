using GameBooster.Core.Config;
using GameBooster.Core.Policy;
using GameBooster.Core.Processes;

namespace GameBooster.Core.Tuning;

/// <summary>
/// While game mode is active, polls for game processes that were not running when it started
/// (e.g. the game was launched after pressing the hotkey) and reports each one once.
/// </summary>
public sealed class GameWatcher : IDisposable
{
    private readonly IProcessSource _source;
    private readonly Func<AppConfig> _config;
    private readonly int _selfPid;
    private readonly Action<ProcessInfo> _onNewGame;
    private readonly TimeSpan _interval;
    private readonly HashSet<(int, long)> _seen = new();
    private readonly object _lock = new();
    private Timer? _timer;
    private bool _running;

    public GameWatcher(IProcessSource source, Func<AppConfig> config, int selfPid,
        Action<ProcessInfo> onNewGame, TimeSpan? interval = null)
    {
        _source = source;
        _config = config;
        _selfPid = selfPid;
        _onNewGame = onNewGame;
        _interval = interval ?? TimeSpan.FromSeconds(2);
    }

    public void Start(IEnumerable<ProcessInfo> alreadyHandled)
    {
        lock (_lock)
        {
            _seen.Clear();
            foreach (var p in alreadyHandled) _seen.Add((p.Pid, p.StartTimeUtcTicks));
            _running = true;
            _timer?.Dispose();
            _timer = new Timer(_ => Tick(), null, _interval, _interval);
        }
    }

    public void Stop()
    {
        lock (_lock) // waits for an in-flight tick, so no callback runs after Stop returns
        {
            _running = false;
            _timer?.Dispose();
            _timer = null;
        }
    }

    internal void Tick()
    {
        if (!Monitor.TryEnter(_lock)) return; // previous tick still running
        try
        {
            if (!_running) return;
            var games = new KillPolicy(_config(), _selfPid).Classify(_source.Snapshot())
                .Where(c => c.Verdict == Verdict.Game).Select(c => c.Process);
            foreach (var g in games)
                if (_seen.Add((g.Pid, g.StartTimeUtcTicks)))
                    _onNewGame(g);
        }
        catch (Exception)
        {
            // a failed poll is retried on the next tick
        }
        finally
        {
            Monitor.Exit(_lock);
        }
    }

    public void Dispose() => Stop();
}
