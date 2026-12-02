using GameBooster.Core.Processes;

namespace GameBooster.Core.Termination;

public enum Outcome { ClosedGracefully, Killed, AlreadyExited, Failed, Cancelled }

public sealed record TerminationResult(ProcessInfo Process, Outcome Outcome, string? Error = null);

public sealed record TerminationReport(IReadOnlyList<TerminationResult> Results)
{
    public IEnumerable<TerminationResult> Closed =>
        Results.Where(r => r.Outcome is Outcome.ClosedGracefully or Outcome.Killed);

    public IEnumerable<TerminationResult> Failed => Results.Where(r => r.Outcome == Outcome.Failed);

    public long FreedBytesEstimate => Closed.Sum(r => r.Process.WorkingSetBytes);

    public bool WasCancelled => Results.Any(r => r.Outcome == Outcome.Cancelled);
}

/// <summary>
/// Two-phase close: polite WM_CLOSE to windowed targets, wait up to the graceful timeout,
/// then TerminateProcess on whatever is still alive. Only the listed targets are killed
/// (never whole trees) so protected children are not taken down.
/// Cancellation before phase 2 leaves remaining processes untouched.
/// </summary>
public sealed class ProcessTerminator
{
    private readonly IProcessController _controller;
    private readonly TimeSpan _pollInterval;

    public ProcessTerminator(IProcessController controller, TimeSpan? pollInterval = null)
    {
        _controller = controller;
        _pollInterval = pollInterval ?? TimeSpan.FromMilliseconds(100);
    }

    public async Task<TerminationReport> CloseAsync(
        IReadOnlyList<ProcessInfo> targets, TimeSpan gracefulTimeout, CancellationToken ct = default)
    {
        var outcomes = new Dictionary<ProcessInfo, TerminationResult>();
        var pending = new List<ProcessInfo>();
        var politelyAsked = new HashSet<ProcessInfo>();

        if (ct.IsCancellationRequested)
            return new(targets.Select(t => new TerminationResult(t, Outcome.Cancelled)).ToList());

        // Phase 1: polite close.
        foreach (var p in targets)
        {
            if (_controller.GetState(p) == AliveState.Exited)
            {
                outcomes[p] = new(p, Outcome.AlreadyExited);
                continue;
            }
            if (p.HasMainWindow && Safe(() => _controller.RequestClose(p))) politelyAsked.Add(p);
            pending.Add(p);
        }

        // Wait for politely-asked processes to exit.
        if (politelyAsked.Count > 0)
        {
            var deadline = DateTime.UtcNow + gracefulTimeout;
            try
            {
                while (politelyAsked.Any(p => !outcomes.ContainsKey(p)) && DateTime.UtcNow < deadline)
                {
                    await Task.Delay(_pollInterval, ct).ConfigureAwait(false);
                    foreach (var p in politelyAsked)
                        if (!outcomes.ContainsKey(p) && _controller.GetState(p) == AliveState.Exited)
                            outcomes[p] = new(p, Outcome.ClosedGracefully);
                }
            }
            catch (OperationCanceledException)
            {
                // fall through: remaining are reported as Cancelled
            }
        }

        // Phase 2: force kill the rest (children first so parents don't respawn them).
        var remaining = pending.Where(p => !outcomes.ContainsKey(p)).OrderByDescending(p => p.StartTimeUtcTicks);
        foreach (var p in remaining)
        {
            if (ct.IsCancellationRequested)
            {
                outcomes[p] = new(p, Outcome.Cancelled);
                continue;
            }
            string? error = null;
            var result = SafeKill(p, ref error);
            outcomes[p] = result switch
            {
                KillResult.Killed => new(p, Outcome.Killed),
                KillResult.AlreadyExited => new(p, politelyAsked.Contains(p) ? Outcome.ClosedGracefully : Outcome.AlreadyExited),
                _ => new(p, Outcome.Failed, error),
            };
        }

        return new(targets.Select(t => outcomes[t]).ToList());
    }

    private KillResult SafeKill(ProcessInfo p, ref string? error)
    {
        try
        {
            return _controller.Kill(p, out error);
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return KillResult.Failed;
        }
    }

    private static bool Safe(Func<bool> f)
    {
        try { return f(); } catch { return false; }
    }
}
