using GameBooster.Core.Config;
using GameBooster.Core.Native;
using GameBooster.Core.Tuning;

namespace GameBooster.Core.Tests;

public class PowerTweakTests
{
    private sealed class FakePower : IPowerApi
    {
        public Guid? Scheme { get; set; } = PowerGuids.Balanced;
        public Guid? Overlay { get; set; } = Guid.Empty;
        public bool? Battery { get; set; } = false;
        public bool OverlayWorks { get; set; } = true;
        public HashSet<Guid> Schemes { get; } = new() { PowerGuids.Balanced, PowerGuids.HighPerformance };

        public Guid? GetActiveScheme() => Scheme;
        public bool SetActiveScheme(Guid s) { if (!Schemes.Contains(s)) return false; Scheme = s; return true; }
        public Guid? GetOverlay() => Overlay;
        public bool SetOverlay(Guid o) { if (!OverlayWorks || Overlay is null) return false; Overlay = o; return true; }
        public bool? IsOnBattery() => Battery;
    }

    private static readonly TweakContext Ctx = new(new AppConfig(), Array.Empty<Policy.Classification>());

    [Fact]
    public void Balanced_UsesOverlay_AndReverts()
    {
        var p = new FakePower();
        var t = new PowerTweak(p);
        Assert.True(t.Apply(Ctx).Changed);
        Assert.Equal(PowerGuids.OverlayBestPerformance, p.Overlay);
        Assert.Equal(PowerGuids.Balanced, p.Scheme);

        t.Revert(t.CaptureState()!.Value);
        Assert.Equal(Guid.Empty, p.Overlay);
    }

    [Fact]
    public void NoOverlay_SwitchesPlan_AndReverts()
    {
        var p = new FakePower { Overlay = null };
        var t = new PowerTweak(p);
        t.Apply(Ctx);
        Assert.Equal(PowerGuids.HighPerformance, p.Scheme);

        new PowerTweak(p).Revert(t.CaptureState()!.Value);
        Assert.Equal(PowerGuids.Balanced, p.Scheme);
    }

    [Fact]
    public void AlreadyHighPerformance_NoChange_NoState()
    {
        var t = new PowerTweak(new FakePower { Scheme = PowerGuids.HighPerformance });
        Assert.False(t.Apply(Ctx).Changed);
        Assert.Null(t.CaptureState());
    }

    [Fact]
    public void OnBattery_Warns()
    {
        var r = new PowerTweak(new FakePower { Battery = true }).Apply(Ctx);
        Assert.True(r.IsWarning);
        Assert.Contains("電池", r.Message);
    }

    [Fact]
    public void NothingSupported_IsSkippedWithWarning()
    {
        var p = new FakePower { Scheme = Guid.NewGuid(), Overlay = null };
        p.Schemes.Remove(PowerGuids.HighPerformance);
        var t = new PowerTweak(p);
        var r = t.Apply(Ctx);
        Assert.False(r.Changed);
        Assert.Null(t.CaptureState());
    }
}
