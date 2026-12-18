using System.Runtime.Versioning;

namespace GameBooster.Core.Memory;

public interface IMemoryApi
{
    bool IsElevated { get; }
    long GetAvailableBytes();
    bool PurgeStandbyList(out string? message);
}

[SupportedOSPlatform("windows")]
public sealed class WindowsMemoryApi : IMemoryApi
{
    public bool IsElevated
    {
        get
        {
            using var id = System.Security.Principal.WindowsIdentity.GetCurrent();
            return new System.Security.Principal.WindowsPrincipal(id)
                .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        }
    }

    public long GetAvailableBytes() => MemoryStatus.GetPhysical().Available;

    public bool PurgeStandbyList(out string? message) => MemoryTrimmer.TryPurgeStandbyList(out message);
}

/// <summary>
/// Berserk mode: periodically checks free RAM and purges the standby list when it runs low,
/// at most once per cooldown so the file cache isn't thrashed.
/// </summary>
public sealed class MemoryGuard : IDisposable
{
    private readonly IMemoryApi _api;
    private readonly Func<DateTime> _clock;
    private readonly TimeSpan _interval;
    private readonly TimeSpan _cooldown;
    private readonly object _lock = new();
    private Timer? _timer;
    private bool _running;
    private long _thresholdBytes;
    private DateTime _lastPurge = DateTime.MinValue;

    /// <summary>Raised after a successful purge with (availableBefore, availableAfter).</summary>
    public event Action<long, long>? Purged;

    public int PurgeCount { get; private set; }

    public MemoryGuard(IMemoryApi api, Func<DateTime>? clock = null, TimeSpan? interval = null, TimeSpan? cooldown = null)
    {
        _api = api;
        _clock = clock ?? (() => DateTime.UtcNow);
        _interval = interval ?? TimeSpan.FromSeconds(30);
        _cooldown = cooldown ?? TimeSpan.FromMinutes(2);
    }

    public bool CanRun => _api.IsElevated;

    public void Start(long thresholdBytes)
    {
        lock (_lock)
        {
            _thresholdBytes = thresholdBytes;
            _lastPurge = DateTime.MinValue;
            PurgeCount = 0;
            _running = true;
            _timer?.Dispose();
            _timer = new Timer(_ => Tick(), null, _interval, _interval);
        }
    }

    public void Stop()
    {
        lock (_lock) // waits for an in-flight tick
        {
            _running = false;
            _timer?.Dispose();
            _timer = null;
        }
    }

    internal void Tick()
    {
        if (!Monitor.TryEnter(_lock)) return;
        try
        {
            if (!_running) return;
            var now = _clock();
            if (now - _lastPurge < _cooldown) return;
            var before = _api.GetAvailableBytes();
            if (before <= 0 || before >= _thresholdBytes) return;
            if (!_api.PurgeStandbyList(out _)) return;
            _lastPurge = now;
            PurgeCount++;
            Purged?.Invoke(before, _api.GetAvailableBytes());
        }
        catch (Exception)
        {
            // retry next tick
        }
        finally
        {
            Monitor.Exit(_lock);
        }
    }

    public void Dispose() => Stop();
}
