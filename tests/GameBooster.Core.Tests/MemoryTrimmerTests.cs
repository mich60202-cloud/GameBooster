using GameBooster.Core.Memory;
using GameBooster.Core.Policy;
using static GameBooster.Core.Tests.FakeProcessSource;

namespace GameBooster.Core.Tests;

public class MemoryTrimmerTests
{
    [Fact]
    public void SelectTrimCandidates_OnlyProtectedUserApps()
    {
        var input = new[]
        {
            new Classification(P(1, "Discord.exe"), Verdict.Protected, ""),
            new Classification(P(2, "dwm.exe"), Verdict.Protected, ""),
            new Classification(P(3, "Game.exe"), Verdict.Game, ""),
            new Classification(P(4, "chrome.exe"), Verdict.Target, ""),
            new Classification(P(5, "svc.exe", session: 0, currentUser: false), Verdict.Protected, ""),
        };
        Assert.Equal(new[] { 1 }, MemoryTrimmer.SelectTrimCandidates(input).Select(p => p.Pid));
    }

    [Fact]
    public void Run_OnNonWindows_IsNoOp()
    {
        if (OperatingSystem.IsWindows()) return;
        var r = MemoryTrimmer.Run(new[] { P(1, "a.exe") }, purgeStandby: true);
        Assert.Equal(0, r.TrimmedProcesses);
        Assert.False(r.StandbyPurged);
    }
}
