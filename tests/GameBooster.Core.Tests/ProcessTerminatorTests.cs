using GameBooster.Core.Processes;
using GameBooster.Core.Termination;
using static GameBooster.Core.Tests.FakeProcessSource;

namespace GameBooster.Core.Tests;

public class ProcessTerminatorTests
{
    private sealed class FakeController : IProcessController
    {
        public HashSet<int> Alive { get; } = new();
        public HashSet<int> ClosesOnRequest { get; } = new();
        public HashSet<int> Unkillable { get; } = new();
        public List<int> Killed { get; } = new();
        public List<int> CloseRequests { get; } = new();

        public AliveState GetState(ProcessInfo p) => Alive.Contains(p.Pid) ? AliveState.Alive : AliveState.Exited;

        public bool RequestClose(ProcessInfo p)
        {
            CloseRequests.Add(p.Pid);
            if (ClosesOnRequest.Contains(p.Pid)) Alive.Remove(p.Pid);
            return true;
        }

        public KillResult Kill(ProcessInfo p, out string? error)
        {
            error = null;
            if (!Alive.Contains(p.Pid)) return KillResult.AlreadyExited;
            if (Unkillable.Contains(p.Pid)) { error = "denied"; return KillResult.Failed; }
            Alive.Remove(p.Pid);
            Killed.Add(p.Pid);
            return KillResult.Killed;
        }
    }

    private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(5);

    [Fact]
    public async Task Windowed_ClosesGracefully_Windowless_IsKilled()
    {
        var c = new FakeController { Alive = { 1, 2 }, ClosesOnRequest = { 1 } };
        var targets = new[] { P(1, "a.exe"), P(2, "b.exe", window: false) };

        var report = await new ProcessTerminator(c, Poll).CloseAsync(targets, TimeSpan.FromSeconds(1));

        Assert.Equal(Outcome.ClosedGracefully, report.Results[0].Outcome);
        Assert.Equal(Outcome.Killed, report.Results[1].Outcome);
        Assert.Equal(new[] { 1 }, c.CloseRequests);
        Assert.Equal(200L << 20, report.FreedBytesEstimate);
    }

    [Fact]
    public async Task Windowed_IgnoringClose_IsKilledAfterTimeout()
    {
        var c = new FakeController { Alive = { 1 } };
        var report = await new ProcessTerminator(c, Poll).CloseAsync(new[] { P(1, "a.exe") }, TimeSpan.FromMilliseconds(30));

        Assert.Equal(Outcome.Killed, report.Results[0].Outcome);
        Assert.Contains(1, c.CloseRequests);
    }

    [Fact]
    public async Task AlreadyExited_And_Failures_AreReported()
    {
        var c = new FakeController { Alive = { 2 }, Unkillable = { 2 } };
        var report = await new ProcessTerminator(c, Poll)
            .CloseAsync(new[] { P(1, "gone.exe"), P(2, "locked.exe", window: false) }, TimeSpan.Zero);

        Assert.Equal(Outcome.AlreadyExited, report.Results[0].Outcome);
        Assert.Equal(Outcome.Failed, report.Results[1].Outcome);
        Assert.Equal("denied", report.Results[1].Error);
        Assert.Single(report.Failed);
    }

    [Fact]
    public async Task Cancelled_DuringWait_KillsNothing()
    {
        var c = new FakeController { Alive = { 1, 2 } };
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(30));
        var report = await new ProcessTerminator(c, Poll)
            .CloseAsync(new[] { P(1, "a.exe"), P(2, "b.exe", window: false) }, TimeSpan.FromSeconds(5), cts.Token);

        Assert.Empty(c.Killed);
        Assert.True(report.WasCancelled);
        Assert.All(report.Results, r => Assert.Equal(Outcome.Cancelled, r.Outcome));
    }

    [Fact]
    public async Task ControllerThrowing_IsReportedAsFailed()
    {
        var report = await new ProcessTerminator(new ThrowingController(), Poll)
            .CloseAsync(new[] { P(1, "a.exe", window: false) }, TimeSpan.Zero);
        Assert.Equal(Outcome.Failed, report.Results[0].Outcome);
    }

    private sealed class ThrowingController : IProcessController
    {
        public AliveState GetState(ProcessInfo p) => AliveState.Alive;
        public bool RequestClose(ProcessInfo p) => throw new InvalidOperationException();
        public KillResult Kill(ProcessInfo p, out string? error) => throw new InvalidOperationException("boom");
    }
}
