using GameBooster.Core.Memory;

namespace GameBooster.Core.Tests;

public class MemoryGuardTests
{
    private sealed class Api : IMemoryApi
    {
        public bool IsElevated { get; set; } = true;
        public long Available { get; set; }
        public int Purges { get; private set; }
        public long GetAvailableBytes() => Available;
        public bool PurgeStandbyList(out string? m) { m = null; Purges++; Available += 2L << 30; return true; }
    }

    private const long GB = 1L << 30;

    [Fact]
    public void PurgesBelowThreshold_RespectsCooldown_StopsWhenStopped()
    {
        var api = new Api { Available = GB / 2 };
        var now = new DateTime(2026, 1, 1);
        using var g = new MemoryGuard(api, () => now, TimeSpan.FromHours(1), TimeSpan.FromMinutes(2));
        long? after = null;
        g.Purged += (_, a) => after = a;
        g.Start(GB);

        g.Tick();
        Assert.Equal(1, api.Purges);
        Assert.Equal(GB / 2 + 2 * GB, after);

        api.Available = GB / 2;
        now = now.AddMinutes(1);
        g.Tick();
        Assert.Equal(1, api.Purges); // cooldown

        now = now.AddMinutes(2);
        g.Tick();
        Assert.Equal(2, api.Purges);

        g.Stop();
        api.Available = GB / 2;
        now = now.AddMinutes(5);
        g.Tick();
        Assert.Equal(2, api.Purges);
    }

    [Fact]
    public void AboveThreshold_DoesNothing()
    {
        var api = new Api { Available = 3 * GB };
        using var g = new MemoryGuard(api, interval: TimeSpan.FromHours(1));
        g.Start(GB);
        g.Tick();
        Assert.Equal(0, api.Purges);
    }
}
