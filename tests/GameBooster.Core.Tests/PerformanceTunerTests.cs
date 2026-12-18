using GameBooster.Core.Config;
using GameBooster.Core.Native;
using GameBooster.Core.Processes;
using GameBooster.Core.Restore;
using GameBooster.Core.Termination;
using GameBooster.Core.Tuning;
using static GameBooster.Core.Tests.FakeProcessSource;

namespace GameBooster.Core.Tests;

public class PerformanceTunerTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "gb-tuner-" + Guid.NewGuid());
    public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

    private sealed class Power : IPowerApi
    {
        public Guid? Overlay { get; set; } = Guid.Empty;
        public Guid? GetActiveScheme() => PowerGuids.Balanced;
        public bool SetActiveScheme(Guid s) => false;
        public Guid? GetOverlay() => Overlay;
        public bool SetOverlay(Guid o) { Overlay = o; return true; }
        public bool? IsOnBattery() => false;
    }

    private sealed class Prio : IPriorityApi
    {
        public Dictionary<int, int> P { get; } = new();
        public int? GetPriority(ProcessInfo p) => P.TryGetValue(p.Pid, out var v) ? v : PriorityClass.Normal;
        public bool SetPriority(ProcessInfo p, int c) { P[p.Pid] = c; return true; }
        public bool DisablePowerThrottling(ProcessInfo p) => true;
    }

    private sealed class Svc : IServiceControl
    {
        public bool IsElevated => false;
        public bool IsRunning(string n) => false;
        public bool HasRunningDependents(string n) => false;
        public bool Stop(string n) => false;
        public bool Start(string n) => true;
    }

    private sealed class Mem : Memory.IMemoryApi
    {
        public bool IsElevated => true;
        public long GetAvailableBytes() => 8L << 30;
        public bool PurgeStandbyList(out string? m) { m = null; return true; }
    }

    private sealed class SvcElevated : IServiceControl
    {
        public HashSet<string> Running { get; } = new() { "WSearch" };
        public List<string> Started { get; } = new();
        public bool IsElevated => true;
        public bool IsRunning(string n) => Running.Contains(n);
        public bool HasRunningDependents(string n) => false;
        public bool Stop(string n) => Running.Remove(n);
        public bool Start(string n) { Started.Add(n); return Running.Add(n); }
    }

    [Fact]
    public async Task Berserk_StopsServices_StartsGuard_AndRevertsOnExit()
    {
        var src = new FakeProcessSource();
        src.Processes.Add(P(900, "GameBooster.exe"));
        var config = new AppConfig { PauseBackgroundDownloads = false };
        var svc = new SvcElevated();
        using var tuner = new PerformanceTuner(Path.Combine(_dir, "s.json"), new FakeRegistry(), new Power(), new Prio(),
            svc, src, () => config, 900, TimeSpan.FromHours(1), new Mem());
        var gm = new GameModeController(() => config, src, new NoKill(),
            new RestoreJournal(Path.Combine(_dir, "r.json")), new NoLaunch(), 900,
            (_, _) => new Memory.TrimReport(0, 0, false, null), tuner: tuner);

        var normal = await gm.EnterAsync(gm.Plan());
        Assert.Contains("WSearch", svc.Running);
        Assert.DoesNotContain(normal.Tweaks, t => t.TweakName == "記憶體守護");
        gm.Exit();

        var berserk = await gm.EnterAsync(gm.Plan(), berserk: true);
        Assert.True(gm.IsBerserk);
        Assert.DoesNotContain("WSearch", svc.Running);
        Assert.Contains(berserk.Tweaks, t => t.TweakName == "記憶體守護" && t.Changed);

        gm.Exit();
        Assert.False(gm.IsBerserk);
        Assert.Equal(new[] { "WSearch" }, svc.Started);
    }

    private sealed class NoKill : IProcessController
    {
        public AliveState GetState(ProcessInfo p) => AliveState.Exited;
        public bool RequestClose(ProcessInfo p) => false;
        public KillResult Kill(ProcessInfo p, out string? e) { e = null; return KillResult.AlreadyExited; }
    }

    private sealed class NoLaunch : IAppLauncher { public void Launch(RestoreEntry e) { } }

    [Fact]
    public async Task EnterAndExit_AppliesAndRevertsTweaks_AndSurvivesRestart()
    {
        var src = new FakeProcessSource();
        src.Processes.AddRange(new[] { P(900, "GameBooster.exe"), P(10, "game.exe", path: @"D:\g\game.exe") });
        var config = new AppConfig { GameExes = { "game.exe" } };
        var power = new Power();
        var prio = new Prio();
        var reg = new FakeRegistry();
        var sessionPath = Path.Combine(_dir, "session.json");

        PerformanceTuner Tuner() => new(sessionPath, reg, power, prio, new Svc(), src, () => config, 900, TimeSpan.FromHours(1));
        GameModeController Gm(PerformanceTuner t) => new(() => config, src, new NoKill(),
            new RestoreJournal(Path.Combine(_dir, "restore.json")), new NoLaunch(), 900,
            (_, _) => new Memory.TrimReport(0, 0, false, null), tuner: t);

        using var tuner = Tuner();
        var gm = Gm(tuner);
        var result = await gm.EnterAsync(gm.Plan());

        Assert.Contains(result.Tweaks, r => r.TweakName == "電源" && r.Changed);
        Assert.Equal(PowerGuids.OverlayBestPerformance, power.Overlay);
        Assert.Equal(PriorityClass.High, prio.P[10]);
        Assert.Equal("GpuPreference=2;", reg.Get(Hive.CurrentUser, GpuPreferenceTweak.Key, @"D:\g\game.exe"));

        // Simulate a crash: a new instance must still be able to revert.
        using var tuner2 = Tuner();
        var gm2 = Gm(tuner2);
        Assert.True(gm2.HasPendingRestore);
        var exit = gm2.Exit();

        Assert.Equal(Guid.Empty, power.Overlay);
        Assert.Equal(PriorityClass.Normal, prio.P[10]);
        Assert.NotEmpty(exit.Reverted);
        Assert.False(gm2.HasPendingRestore);
    }
}
