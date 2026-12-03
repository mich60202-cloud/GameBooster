using GameBooster.Core.Config;
using GameBooster.Core.Policy;
using GameBooster.Core.Processes;
using static GameBooster.Core.Tests.FakeProcessSource;

namespace GameBooster.Core.Tests;

public class KillPolicyTests
{
    private const int Self = 900;

    private static List<ProcessInfo> BaseSnapshot() => new()
    {
        P(4, "System", parent: 0, window: false, session: 0, currentUser: false),
        P(600, "svchost.exe", window: false, session: 0, currentUser: false),
        P(700, "explorer.exe", parent: 650),
        P(Self, "GameBooster.exe", parent: 700),
    };

    private static Dictionary<int, Classification> Run(AppConfig config, List<ProcessInfo> snapshot) =>
        new KillPolicy(config, Self).Classify(snapshot).ToDictionary(c => c.Process.Pid);

    [Fact]
    public void Session0_And_OtherUsers_AreProtected()
    {
        var s = BaseSnapshot();
        s.Add(P(10, "chrome.exe", session: 0, currentUser: false));
        s.Add(P(11, "chrome.exe", currentUser: false));
        s.Add(P(12, "chrome.exe", session: 2));
        var r = Run(new AppConfig(), s);

        Assert.Equal(Verdict.Protected, r[4].Verdict);
        Assert.Equal(Verdict.Protected, r[600].Verdict);
        Assert.Equal(Verdict.Protected, r[10].Verdict);
        Assert.Equal(Verdict.Protected, r[11].Verdict);
        Assert.Equal(Verdict.Protected, r[12].Verdict);
    }

    [Theory]
    [InlineData("ctfmon.exe")]
    [InlineData("CTFMON")]
    [InlineData("dwm.exe")]
    [InlineData("explorer.exe")]
    public void SystemCritical_IsProtected_EvenIfInAlwaysKill(string name)
    {
        var s = BaseSnapshot();
        s.Add(P(20, name));
        var r = Run(new AppConfig { AlwaysKillNames = { name } }, s);
        Assert.Equal(Verdict.Protected, r[20].Verdict);
    }

    [Fact]
    public void Game_ByName_And_Descendants_AreGame()
    {
        var s = BaseSnapshot();
        s.Add(P(30, "Game.exe", parent: 700));
        s.Add(P(31, "CrashHandler.exe", parent: 30));
        s.Add(P(32, "Helper.exe", parent: 31));
        s.Add(P(33, "chrome.exe", parent: 700));
        var r = Run(new AppConfig { GameExes = { "game" } }, s);

        Assert.Equal(Verdict.Game, r[30].Verdict);
        Assert.Equal(Verdict.Game, r[31].Verdict);
        Assert.Equal(Verdict.Game, r[32].Verdict);
        Assert.Equal(Verdict.Target, r[33].Verdict);
    }

    [Fact]
    public void Game_ByFullPath_MatchesOnlyThatPath()
    {
        var s = BaseSnapshot();
        s.Add(P(40, "launcher.exe", path: @"D:\Games\A\launcher.exe"));
        s.Add(P(41, "launcher.exe", path: @"D:\Other\launcher.exe"));
        var r = Run(new AppConfig { GameExes = { @"d:\games\a\LAUNCHER.EXE" } }, s);

        Assert.Equal(Verdict.Game, r[40].Verdict);
        Assert.Equal(Verdict.Target, r[41].Verdict);
    }

    [Fact]
    public void Descendant_WithReusedParentPid_IsNotGame()
    {
        var s = BaseSnapshot();
        s.Add(P(50, "Game.exe") with { StartTimeUtcTicks = 5000 });
        s.Add(P(51, "old.exe", parent: 50) with { StartTimeUtcTicks = 100 }); // older than "parent" => PID reuse
        var r = Run(new AppConfig { GameExes = { "Game.exe" } }, s);

        Assert.Equal(Verdict.Target, r[51].Verdict);
    }

    [Fact]
    public void Self_IsProtected_ButParentIsNot()
    {
        var s = BaseSnapshot();
        s.Add(P(60, "chrome.exe", parent: 700));
        s[3] = s[3] with { ParentPid = 60 }; // launched from Chrome's download bar
        var r = Run(new AppConfig(), s);

        Assert.Equal(Verdict.Protected, r[Self].Verdict);
        Assert.Equal(Verdict.Target, r[60].Verdict);
    }

    [Fact]
    public void ChildrenOfUserProtected_AreProtected_ButNotChildrenOfSystemCritical()
    {
        var s = BaseSnapshot();
        s.Add(P(61, "HYP.exe", parent: 700));
        s.Add(P(62, "QtWebEngineProcess.exe", parent: 61));
        s.Add(P(63, "notepad.exe", parent: 700));
        var r = Run(new AppConfig { ProtectedNames = { "HYP", "explorer" } }, s);

        Assert.Equal(Verdict.Protected, r[61].Verdict);
        Assert.Equal(Verdict.Protected, r[62].Verdict);
        Assert.Equal(Verdict.Target, r[63].Verdict);
    }

    [Fact]
    public void GameLaunchedByProtectedLauncher_IsStillGame()
    {
        var s = BaseSnapshot();
        s.Add(P(61, "HYP.exe", parent: 700));
        s.Add(P(64, "ZenlessZoneZero.exe", parent: 61));
        var r = Run(new AppConfig { GameExes = { "ZenlessZoneZero.exe" } }, s);
        Assert.Equal(Verdict.Game, r[64].Verdict);
    }

    [Fact]
    public void UserProtected_IsProtected_AndAlwaysKill_Overrides()
    {
        var s = BaseSnapshot();
        s.Add(P(70, "Discord.exe"));
        s.Add(P(71, "steam.exe"));
        var config = new AppConfig { AlwaysKillNames = { "steam.exe" } };
        var r = Run(config, s);

        Assert.Equal(Verdict.Protected, r[70].Verdict);
        Assert.Equal(Verdict.Target, r[71].Verdict);
    }

    [Fact]
    public void Everything_Else_IsTarget_IncludingWindowless()
    {
        var s = BaseSnapshot();
        s.Add(P(80, "chrome.exe"));
        s.Add(P(81, "OneDrive.exe", window: false));
        var r = Run(new AppConfig(), s);

        Assert.Equal(Verdict.Target, r[80].Verdict);
        Assert.Equal(Verdict.Target, r[81].Verdict);
    }

    [Fact]
    public void GameName_StartedLater_OutsideTree_StillGame()
    {
        var s = BaseSnapshot();
        s.Add(P(90, "game.exe", parent: 9999));
        var r = Run(new AppConfig { GameExes = { "Game.exe" } }, s);
        Assert.Equal(Verdict.Game, r[90].Verdict);
    }

    [Fact]
    public void ParentCycle_DoesNotHang()
    {
        var s = new List<ProcessInfo>
        {
            P(Self, "GameBooster.exe", parent: 2),
            P(2, "a.exe", parent: 3),
            P(3, "b.exe", parent: 2),
        };
        var r = Run(new AppConfig { GameExes = { "a.exe" } }, s);
        Assert.Equal(3, r.Count);
    }

    [Theory]
    [InlineData("chrome.exe", "chrome")]
    [InlineData(@"C:\x\Chrome.EXE", "Chrome")]
    [InlineData(" steam ", "steam")]
    public void NormalizeName_StripsPathAndExe(string input, string expected) =>
        Assert.Equal(expected, KillPolicy.NormalizeName(input));
}
