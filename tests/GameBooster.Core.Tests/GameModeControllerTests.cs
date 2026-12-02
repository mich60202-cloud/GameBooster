using GameBooster.Core.Config;
using GameBooster.Core.Memory;
using GameBooster.Core.Processes;
using GameBooster.Core.Restore;
using GameBooster.Core.Termination;
using static GameBooster.Core.Tests.FakeProcessSource;

namespace GameBooster.Core.Tests;

public class GameModeControllerTests : IDisposable
{
    private readonly string _journalPath = Path.Combine(Path.GetTempPath(), "gb-gm-" + Guid.NewGuid() + ".json");
    public void Dispose() => File.Delete(_journalPath);

    private sealed class KillAll : IProcessController
    {
        public HashSet<int> Dead { get; } = new();
        public AliveState GetState(ProcessInfo p) => Dead.Contains(p.Pid) ? AliveState.Exited : AliveState.Alive;
        public bool RequestClose(ProcessInfo p) => false;
        public KillResult Kill(ProcessInfo p, out string? error) { error = null; Dead.Add(p.Pid); return KillResult.Killed; }
    }

    private sealed class Launcher : IAppLauncher
    {
        public List<string> Launched { get; } = new();
        public void Launch(RestoreEntry e) => Launched.Add(e.Name);
    }

    [Fact]
    public async Task FullCycle_ClosesTargets_TrimsSurvivors_RelaunchesOnExit()
    {
        var src = new FakeProcessSource();
        src.Processes.AddRange(new[]
        {
            P(900, "GameBooster.exe", parent: 700),
            P(700, "explorer.exe", parent: 1),
            P(10, "Game.exe", parent: 700),
            P(11, "chrome.exe", parent: 700),
            P(12, "Discord.exe", parent: 700),
        });
        var config = new AppConfig { GameExes = { "Game.exe" } };
        var killer = new KillAll();
        var launcher = new Launcher();
        List<int>? trimmed = null;
        var gm = new GameModeController(() => config, src, killer, new RestoreJournal(_journalPath), launcher, 900,
            (c, purge) => { trimmed = c.Select(p => p.Pid).ToList(); return new TrimReport(0, 0, false, null); });

        var plan = gm.Plan();
        Assert.True(plan.GameRunning);
        Assert.Equal(new[] { 11 }, plan.Targets.Select(p => p.Pid));

        var result = await gm.EnterAsync(plan);
        Assert.True(gm.IsActive);
        Assert.Equal(new[] { 11 }, killer.Dead);
        Assert.Contains(12, trimmed!);
        Assert.DoesNotContain(10, trimmed!);
        Assert.True(gm.HasPendingRestore);

        gm.Exit();
        Assert.False(gm.IsActive);
        Assert.Equal(new[] { "chrome.exe" }, launcher.Launched);
        Assert.False(gm.HasPendingRestore);
        _ = result;
    }

    [Fact]
    public void Exit_WithRestoreDisabled_ClearsWithoutLaunching()
    {
        var journal = new RestoreJournal(_journalPath);
        journal.Record(new[] { P(1, "a.exe", parent: 700) });
        var launcher = new Launcher();
        var gm = new GameModeController(() => new AppConfig { RestoreOnExit = false }, new FakeProcessSource(),
            new KillAll(), journal, launcher, 900);

        gm.Exit();
        Assert.Empty(launcher.Launched);
        Assert.False(gm.HasPendingRestore);
    }
}
