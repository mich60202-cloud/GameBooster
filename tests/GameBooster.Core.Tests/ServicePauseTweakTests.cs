using GameBooster.Core.Config;
using GameBooster.Core.Native;
using GameBooster.Core.Tuning;

namespace GameBooster.Core.Tests;

public class ServicePauseTweakTests
{
    private sealed class FakeServices : IServiceControl
    {
        public bool IsElevated { get; set; } = true;
        public HashSet<string> Running { get; } = new(StringComparer.OrdinalIgnoreCase);
        public List<string> Started { get; } = new();
        public bool IsRunning(string n) => Running.Contains(n);
        public bool HasRunningDependents(string n) => false;
        public bool Stop(string n) => Running.Remove(n);
        public bool Start(string n) { Started.Add(n); return Running.Add(n) || true; }
    }

    private static readonly TweakContext Ctx = new(new AppConfig(), Array.Empty<Policy.Classification>());

    [Fact]
    public void StopsRunning_RestartsOnlyThose()
    {
        var svc = new FakeServices { Running = { "wuauserv" } };
        var t = new ServicePauseTweak(svc);
        Assert.True(t.Apply(Ctx).Changed);
        Assert.Empty(svc.Running);

        new ServicePauseTweak(svc).Revert(t.CaptureState()!.Value);
        Assert.Equal(new[] { "wuauserv" }, svc.Started);
    }

    [Fact]
    public void NotElevated_Skips()
    {
        var svc = new FakeServices { IsElevated = false, Running = { "wuauserv" } };
        var t = new ServicePauseTweak(svc);
        Assert.False(t.Apply(Ctx).Changed);
        Assert.Contains("wuauserv", svc.Running);
        Assert.Null(t.CaptureState());
    }
}
