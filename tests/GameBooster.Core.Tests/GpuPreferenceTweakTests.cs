using GameBooster.Core.Config;
using GameBooster.Core.Native;
using GameBooster.Core.Policy;
using GameBooster.Core.Tuning;
using static GameBooster.Core.Tests.FakeProcessSource;

namespace GameBooster.Core.Tests;

public class GpuPreferenceTweakTests
{
    private const string Game = @"D:\Games\game.exe";

    private static TweakContext Ctx(AppConfig? config = null, params Classification[] c) => new(config ?? new AppConfig(), c);

    [Fact]
    public void RunningGame_GetsHighPerformance()
    {
        var reg = new FakeRegistry();
        var r = new GpuPreferenceTweak(reg).Apply(Ctx(null, new Classification(P(1, "game.exe", path: Game), Verdict.Game, "")));

        Assert.True(r.Changed);
        Assert.Equal("GpuPreference=2;", reg.Get(Hive.CurrentUser, GpuPreferenceTweak.Key, Game));
    }

    [Fact]
    public void ConfiguredFullPath_IsSet_EvenIfNotRunning_NameOnlyIgnored()
    {
        var reg = new FakeRegistry();
        var r = new GpuPreferenceTweak(reg).Apply(Ctx(new AppConfig { GameExes = { Game, "other.exe" } }));

        Assert.True(r.Changed);
        Assert.Equal(1, reg.Writes);
    }

    [Fact]
    public void PreservesOtherFields_AndSkipsWhenAlreadySet()
    {
        var reg = new FakeRegistry();
        reg.Set(Hive.CurrentUser, GpuPreferenceTweak.Key, Game, "SwapEffectUpgradeEnable=1;GpuPreference=1;");
        var t = new GpuPreferenceTweak(reg);

        Assert.True(t.EnsureHighPerformance(Game));
        Assert.Equal("SwapEffectUpgradeEnable=1;GpuPreference=2;", reg.Get(Hive.CurrentUser, GpuPreferenceTweak.Key, Game));

        var t2 = new GpuPreferenceTweak(reg);
        Assert.False(t2.EnsureHighPerformance(Game));
        Assert.Equal(1, reg.Writes);
    }

    [Fact]
    public void NoPaths_IsSkipped()
    {
        var r = new GpuPreferenceTweak(new FakeRegistry()).Apply(Ctx(new AppConfig { GameExes = { "game.exe" } }));
        Assert.False(r.Changed);
    }

    [Fact]
    public void OnGameProcess_WarnsToRestart_Once()
    {
        var t = new GpuPreferenceTweak(new FakeRegistry());
        Assert.True(t.OnGameProcess(P(1, "game.exe", path: Game))!.IsWarning);
        Assert.Null(t.OnGameProcess(P(2, "game.exe", path: Game)));
    }
}
