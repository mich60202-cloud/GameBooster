using GameBooster.Core.Config;
using GameBooster.Core.Memory;
using GameBooster.Core.Policy;
using GameBooster.Core.Processes;
using GameBooster.Core.Restore;
using GameBooster.Core.Termination;

namespace GameBooster.Core;

public sealed record GameModePlan(IReadOnlyList<Classification> Classified)
{
    public IReadOnlyList<ProcessInfo> Targets { get; } =
        Classified.Where(c => c.Verdict == Verdict.Target).Select(c => c.Process).ToList();

    public bool GameRunning => Classified.Any(c => c.Verdict == Verdict.Game);

    public long TargetBytes => Targets.Sum(p => p.WorkingSetBytes);
}

public sealed record GameModeResult(TerminationReport Termination, TrimReport? Trim);

/// <summary>Orchestrates one game-mode session: plan → close → record → trim, and exit → relaunch.</summary>
public sealed class GameModeController
{
    private readonly Func<AppConfig> _config;
    private readonly IProcessSource _source;
    private readonly ProcessTerminator _terminator;
    private readonly RestoreJournal _journal;
    private readonly IAppLauncher _launcher;
    private readonly int _selfPid;
    private readonly Func<IEnumerable<ProcessInfo>, bool, TrimReport> _trim;

    public GameModeController(
        Func<AppConfig> config,
        IProcessSource source,
        IProcessController controller,
        RestoreJournal journal,
        IAppLauncher launcher,
        int selfPid,
        Func<IEnumerable<ProcessInfo>, bool, TrimReport>? trim = null,
        TimeSpan? pollInterval = null)
    {
        _config = config;
        _source = source;
        _terminator = new ProcessTerminator(controller, pollInterval);
        _journal = journal;
        _launcher = launcher;
        _selfPid = selfPid;
        _trim = trim ?? MemoryTrimmer.Run;
    }

    public bool IsActive { get; private set; }

    /// <summary>True if a previous session closed apps that were never relaunched (e.g. after a crash).</summary>
    public bool HasPendingRestore => _journal.Entries.Count > 0;

    public GameModePlan Plan() =>
        new(new KillPolicy(_config(), _selfPid).Classify(_source.Snapshot()));

    public async Task<GameModeResult> EnterAsync(GameModePlan plan, CancellationToken ct = default)
    {
        var config = _config();
        var report = await _terminator
            .CloseAsync(plan.Targets, TimeSpan.FromSeconds(Math.Max(0, config.GracefulTimeoutSeconds)), ct)
            .ConfigureAwait(false);

        var closed = report.Closed.Select(r => r.Process).ToList();
        if (closed.Count > 0) _journal.Record(closed);

        if (report.WasCancelled)
            return new(report, null);

        IsActive = true;
        TrimReport? trim = null;
        if (config.TrimMemory || config.PurgeStandbyList)
        {
            var candidates = config.TrimMemory ? MemoryTrimmer.SelectTrimCandidates(plan.Classified) : Array.Empty<ProcessInfo>();
            trim = _trim(candidates, config.PurgeStandbyList);
        }
        return new(report, trim);
    }

    /// <summary>Leaves game mode; relaunches closed apps if enabled, otherwise forgets them.</summary>
    public IReadOnlyList<RelaunchResult> Exit()
    {
        IsActive = false;
        if (_config().RestoreOnExit) return _journal.RelaunchAll(_launcher);
        _journal.Clear();
        return Array.Empty<RelaunchResult>();
    }
}
