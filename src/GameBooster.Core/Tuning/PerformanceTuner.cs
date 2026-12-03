using System.Runtime.Versioning;
using GameBooster.Core.Config;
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

    /// <summary>Raised (on a thread-pool thread) when a late-started game was tuned.</summary>
    public event Action<IReadOnlyList<TweakResult>>? GameTweaked;

    public PerformanceTuner(string sessionPath, IRegistry registry, IPowerApi power, IPriorityApi priority,
        IServiceControl services, IProcessSource source, Func<AppConfig> config, int selfPid, TimeSpan? watchInterval = null)
    {
        _gpu = new GpuPreferenceTweak(registry);
        _power = new PowerTweak(power);
        _priority = new PriorityTweak(priority);
        _services = new ServicePauseTweak(services);
        _session = new TweakSession(sessionPath, new ITweak[] { _gpu, _power, _priority, _services });
        _watcher = new GameWatcher(source, config, selfPid, OnNewGame, watchInterval);
    }

    [SupportedOSPlatform("windows")]
    public static PerformanceTuner CreateForWindows(string sessionPath, IProcessSource source, Func<AppConfig> config, int selfPid) =>
        new(sessionPath, new WindowsRegistry(), new WindowsPowerApi(), new WindowsPriorityApi(),
            new WindowsServiceControl(), source, config, selfPid);

    /// <summary>Undo state from an earlier run that was never reverted (crash / reboot).</summary>
    public bool HasPending => _session.HasPending;

    public IReadOnlyList<TweakResult> Apply(TweakContext context)
    {
        var results = _session.ApplyAll(context, Enabled(context.Config));
        _watcher.Start(context.GameProcesses);
        return results;
    }

    public IReadOnlyList<TweakResult> Revert()
    {
        _watcher.Stop();
        return _session.RevertAll();
    }

    private IEnumerable<ITweak> Enabled(AppConfig c)
    {
        if (c.PreferDiscreteGpu) yield return _gpu;
        if (c.BoostPower) yield return _power;
        if (c.BoostGamePriority || c.LowerBackgroundPriority) yield return _priority;
        if (c.PauseBackgroundDownloads) yield return _services;
    }

    private void OnNewGame(ProcessInfo game)
    {
        var results = _session.OnGameProcess(game);
        if (results.Count > 0) GameTweaked?.Invoke(results);
    }

    public void Dispose() => _watcher.Dispose();
}
