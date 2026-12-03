using GameBooster.Core.Config;
using GameBooster.Core.Native;
using GameBooster.Core.Policy;
using GameBooster.Core.Processes;
using GameBooster.Core.Tuning;
using static GameBooster.Core.Tests.FakeProcessSource;

namespace GameBooster.Core.Tests;

public class PriorityTweakTests
{
    private sealed class FakeApi : IPriorityApi
    {
        public Dictionary<int, int> Priority { get; } = new();
        public HashSet<int> Unthrottled { get; } = new();
        public long? RequiredStart { get; set; }

        public int? GetPriority(ProcessInfo p) => Priority.TryGetValue(p.Pid, out var v) ? v : null;

        public bool SetPriority(ProcessInfo p, int c)
        {
            if (!Priority.ContainsKey(p.Pid) || (RequiredStart is long s && p.StartTimeUtcTicks != s)) return false;
            Priority[p.Pid] = c;
            return true;
        }

        public bool DisablePowerThrottling(ProcessInfo p) => Unthrottled.Add(p.Pid);
    }

    private static TweakContext Ctx(AppConfig? cfg = null) => new(cfg ?? new AppConfig(), new[]
    {
        new Classification(P(1, "game.exe"), Verdict.Game, ""),
        new Classification(P(2, "steam.exe"), Verdict.Protected, ""),
        new Classification(P(3, "Discord.exe"), Verdict.Protected, ""),
        new Classification(P(4, "dwm.exe"), Verdict.Protected, ""),
        new Classification(P(5, "EpicGamesLauncher.exe"), Verdict.Protected, ""),
    });

    private static FakeApi Api() => new()
    {
        Priority = { [1] = PriorityClass.Normal, [2] = PriorityClass.Normal, [3] = PriorityClass.Normal,
                     [4] = PriorityClass.High, [5] = PriorityClass.AboveNormal },
    };

    [Fact]
    public void Apply_BoostsGame_LowersOnlyNormalNonVoiceBackground_ThenReverts()
    {
        var api = Api();
        var t = new PriorityTweak(api);
        Assert.True(t.Apply(Ctx()).Changed);

        Assert.Equal(PriorityClass.High, api.Priority[1]);
        Assert.Contains(1, api.Unthrottled);
        Assert.Equal(PriorityClass.BelowNormal, api.Priority[2]);
        Assert.Equal(PriorityClass.Normal, api.Priority[3]);      // Discord untouched
        Assert.Equal(PriorityClass.High, api.Priority[4]);        // system-critical untouched
        Assert.Equal(PriorityClass.AboveNormal, api.Priority[5]); // custom priority respected

        new PriorityTweak(api).Revert(t.CaptureState()!.Value);
        Assert.Equal(PriorityClass.Normal, api.Priority[1]);
        Assert.Equal(PriorityClass.Normal, api.Priority[2]);
    }

    [Fact]
    public void LowerBackgroundDisabled_OnlyGameChanges()
    {
        var api = Api();
        new PriorityTweak(api).Apply(Ctx(new AppConfig { LowerBackgroundPriority = false }));
        Assert.Equal(PriorityClass.Normal, api.Priority[2]);
    }

    [Fact]
    public void BoostGameDisabled_GameUntouched()
    {
        var api = Api();
        new PriorityTweak(api).Apply(Ctx(new AppConfig { BoostGamePriority = false }));
        Assert.Equal(PriorityClass.Normal, api.Priority[1]);
        Assert.Equal(PriorityClass.BelowNormal, api.Priority[2]);
    }

    [Fact]
    public void Revert_SkipsReusedPid()
    {
        var api = Api();
        var t = new PriorityTweak(api);
        t.Apply(Ctx());
        var state = t.CaptureState()!.Value;
        api.RequiredStart = 999_999; // every pid now belongs to a different process
        new PriorityTweak(api).Revert(state);
        Assert.Equal(PriorityClass.High, api.Priority[1]);
    }

    [Fact]
    public void OnGameProcess_BoostsOnce()
    {
        var api = Api();
        var t = new PriorityTweak(api);
        t.Apply(new TweakContext(new AppConfig(), Array.Empty<Classification>()));
        api.Priority[9] = PriorityClass.Normal;

        Assert.NotNull(t.OnGameProcess(P(9, "game.exe")));
        Assert.Null(t.OnGameProcess(P(9, "game.exe")));
        Assert.Equal(PriorityClass.High, api.Priority[9]);
        Assert.NotNull(t.CaptureState());
    }
}

public class GameWatcherTests
{
    [Fact]
    public void ReportsOnlyNewGames_Once()
    {
        var src = new FakeProcessSource();
        src.Processes.Add(P(900, "GameBooster.exe"));
        src.Processes.Add(P(10, "game.exe"));
        var seen = new List<int>();
        using var w = new GameWatcher(src, () => new AppConfig { GameExes = { "game.exe" } }, 900,
            p => seen.Add(p.Pid), TimeSpan.FromHours(1));
        w.Start(new[] { src.Processes[1] });

        w.Tick();
        Assert.Empty(seen);

        src.Processes.Add(P(11, "game.exe"));
        src.Processes.Add(P(12, "notgame.exe"));
        w.Tick();
        w.Tick();
        Assert.Equal(new[] { 11 }, seen);

        w.Stop();
        src.Processes.Add(P(13, "game.exe"));
        w.Tick();
        Assert.Equal(new[] { 11 }, seen);
    }
}
