using System.Runtime.Versioning;
using GameBooster.Core.Config;
using GameBooster.Core.Memory;
using GameBooster.Core.Native;
using GameBooster.Core.Processes;

namespace GameBooster.Core.Tuning;

/// <summary>Bundles all performance tweaks, their persisted session and the late-start game watcher.</summary>
public sealed class PerformanceTuner : IDisposable
{
    private readonly TweakSession _session;
    private readonly GameWatcher _watcher;
    private readonly GpuPreferenceTweak _gpu;
    private readonly PowerTweak _power;
    private readonly PriorityTweak _priority;
    private readonly ServicePauseTweak _services;
    private readonly BerserkServiceTweak _berserkServices;
    private readonly MemoryGuard? _guard;
    private readonly Func<AppConfig> _config;

    /// <summary>Raised (on a thread-pool thread) when a late-started game was tuned.</summary>
    public event Action<IReadOnlyList<TweakResult>>? GameTweaked;

    /// <summary>Raised (on a thread-pool thread) when the berserk memory guard purged RAM: (before, after).</summary>
    public event Action<long, long>? MemoryPurged;

    public PerformanceTuner(string sessionPath, IRegistry registry, IPowerApi power, IPriorityApi priority,
        IServiceControl services, IProcessSource source, Func<AppConfig> config, int selfPid, TimeSpan? watchInterval = null,
        IMemoryApi? memory = null)
    {
        _config = config;
        _gpu = new GpuPreferenceTweak(registry);
        _power = new PowerTweak(power);
        _priority = new PriorityTweak(priority);
        _services = new ServicePauseTweak(services);
        _berserkServices = new BerserkServiceTweak(services);
        _session = new TweakSession(sessionPath, new ITweak[] { _gpu, _power, _priority, _services, _berserkServices });
        if (memory is not null)
        {
            _guard = new MemoryGuard(memory);
            _guard.Purged += (before, after) => MemoryPurged?.Invoke(before, after);
        }
        _watcher = new GameWatcher(source, config, selfPid, OnNewGame, watchInterval);
    }

    [SupportedOSPlatform("windows")]
    public static PerformanceTuner CreateForWindows(string sessionPath, IProcessSource source, Func<AppConfig> config, int selfPid) =>
        new(sessionPath, new WindowsRegistry(), new WindowsPowerApi(), new WindowsPriorityApi(),
            new WindowsServiceControl(), source, config, selfPid, memory: new WindowsMemoryApi());

    /// <summary>Undo state from an earlier run that was never reverted (crash / reboot).</summary>
    public bool HasPending => _session.HasPending;

    public IReadOnlyList<TweakResult> Apply(TweakContext context)
    {
        var results = _session.ApplyAll(context, Enabled(context)).Where(r => r.Message.Length > 0).ToList();
        _watcher.Start(context.GameProcesses);
        if (context.Berserk)
        {
            if (_guard is { CanRun: true })
            {
                var mb = Math.Max(256, context.Config.BerserkLowMemoryMB);
                _guard.Start(mb * (1L << 20));
                results.Add(new("記憶體守護", true, $"可用記憶體低於 {mb} MB 時自動清理"));
            }
            else
            {
                results.Add(new("記憶體守護", false, "需要系統管理員身分，略過", true));
            }
        }
        return results;
    }

    public IReadOnlyList<TweakResult> Revert()
    {
        _watcher.Stop();
        _guard?.Stop();
        return _session.RevertAll();
    }

    private IEnumerable<ITweak> Enabled(TweakContext context)
    {
        var c = context.Config;
        if (c.PreferDiscreteGpu) yield return _gpu;
        if (c.BoostPower) yield return _power;
        if (c.BoostGamePriority || c.LowerBackgroundPriority) yield return _priority;
        if (c.PauseBackgroundDownloads) yield return _services;
        if (context.Berserk) yield return _berserkServices;
    }

    private void OnNewGame(ProcessInfo game)
    {
        var results = _session.OnGameProcess(game);
        if (results.Count > 0) GameTweaked?.Invoke(results);
    }

    public void Dispose()
    {
        _watcher.Dispose();
        _guard?.Dispose();
    }
}
