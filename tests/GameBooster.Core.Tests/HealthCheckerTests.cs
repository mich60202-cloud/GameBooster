using GameBooster.Core.Health;
using GameBooster.Core.Native;

namespace GameBooster.Core.Tests;

public class HealthCheckerTests
{
    private sealed class Power : IPowerApi
    {
        public bool? Battery { get; set; }
        public Guid? GetActiveScheme() => null;
        public bool SetActiveScheme(Guid s) => false;
        public Guid? GetOverlay() => null;
        public bool SetOverlay(Guid o) => false;
        public bool? IsOnBattery() => Battery;
    }

    private static HealthItem Item(HealthChecker c, string id) => c.CheckAll().Single(i => i.Id == id);

    [Fact]
    public void Defaults_AreOk_ExceptUnknownHags()
    {
        var c = new HealthChecker(new FakeRegistry(), new Power { Battery = false }, () => false);
        Assert.Equal(HealthStatus.Ok, Item(c, "game-mode").Status);
        Assert.Equal(HealthStatus.Ok, Item(c, "background-recording").Status);
        Assert.Equal(HealthStatus.Ok, Item(c, "power-source").Status);
        Assert.Equal(HealthStatus.Unknown, Item(c, "hags").Status);
    }

    [Fact]
    public void Warnings_AreDetected_AndFixed()
    {
        var reg = new FakeRegistry();
        reg.Set(Hive.CurrentUser, HealthChecker.GameBarKey, "AutoGameModeEnabled", 0);
        reg.Set(Hive.CurrentUser, HealthChecker.GameDvrKey, "HistoricalCaptureEnabled", 1);
        reg.Set(Hive.LocalMachine, HealthChecker.GraphicsDriversKey, "HwSchMode", 1);
        var c = new HealthChecker(reg, new Power { Battery = true }, () => true);

        Assert.All(c.CheckAll(), i => Assert.Equal(HealthStatus.Warning, i.Status));

        c.Fix("game-mode");
        c.Fix("background-recording");
        c.Fix("hags");
        Assert.Equal(HealthStatus.Ok, Item(c, "game-mode").Status);
        Assert.Equal(HealthStatus.Ok, Item(c, "background-recording").Status);
        Assert.Equal(HealthStatus.Ok, Item(c, "hags").Status);
    }

    [Fact]
    public void Hags_RequiresAdmin()
    {
        var reg = new FakeRegistry();
        var msg = new HealthChecker(reg, new Power(), () => false).Fix("hags");
        Assert.Contains("系統管理員", msg);
        Assert.Equal(0, reg.Writes);
    }
}
