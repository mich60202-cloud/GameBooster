using GameBooster.Core.Config;
using GameBooster.Core.Native;
using GameBooster.Core.Tuning;

namespace GameBooster.Core.Tests;

public class BerserkServiceTweakTests
{
    private sealed class Svc : IServiceControl
    {
        public bool IsElevated { get; set; } = true;
        public HashSet<string> Running { get; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> WithDependents { get; } = new(StringComparer.OrdinalIgnoreCase);
        public List<string> Started { get; } = new();
        public bool IsRunning(string n) => Running.Contains(n);
        public bool HasRunningDependents(string n) => WithDependents.Contains(n);
        public bool Stop(string n) => Running.Remove(n);
        public bool Start(string n) { Started.Add(n); Running.Add(n); return true; }
    }

    private static TweakContext Ctx(bool berserk = true) =>
        new(new AppConfig { BerserkServices = { "Custom" } }, Array.Empty<Policy.Classification>(), berserk);

    [Fact]
    public void StopsOnlyRunningAllowListed_RestartsInReverse()
    {
        var svc = new Svc { Running = { "WSearch", "SysMain", "Audiosrv" } };
        var t = new BerserkServiceTweak(svc);
        Assert.True(t.Apply(Ctx()).Changed);

        Assert.Equal(new[] { "Audiosrv" }, svc.Running); // never touched: not on the list
        new BerserkServiceTweak(svc).Revert(t.CaptureState()!.Value);
        Assert.Equal(new[] { "SysMain", "WSearch" }, svc.Started);
    }

    [Fact]
    public void ServiceWithRunningDependents_IsSkipped()
    {
        var svc = new Svc { Running = { "WSearch", "Spooler" }, WithDependents = { "Spooler" } };
        var r = new BerserkServiceTweak(svc).Apply(Ctx());
        Assert.Contains("Spooler", svc.Running);
        Assert.Contains("Spooler", r.Message);
    }

    [Fact]
    public void NotBerserk_OrNotElevated_DoesNothing()
    {
        var svc = new Svc { Running = { "WSearch" } };
        var t = new BerserkServiceTweak(svc);
        t.Apply(Ctx(berserk: false));
        Assert.Null(t.CaptureState());

        svc.IsElevated = false;
        Assert.True(t.Apply(Ctx()).IsWarning);
        Assert.Contains("WSearch", svc.Running);
    }

    [Fact]
    public void AlreadyStoppedByUpdatePause_IsNotRestartedTwice()
    {
        var svc = new Svc { Running = { "wuauserv", "WSearch" } };
        var pause = new ServicePauseTweak(svc);
        var berserk = new BerserkServiceTweak(svc);
        pause.Apply(Ctx());
        berserk.Apply(Ctx());

        new BerserkServiceTweak(svc).Revert(berserk.CaptureState()!.Value);
        new ServicePauseTweak(svc).Revert(pause.CaptureState()!.Value);
        Assert.Single(svc.Started, "wuauserv");
    }
}
