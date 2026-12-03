using System.Text.Json;
using GameBooster.Core.Config;
using GameBooster.Core.Processes;
using GameBooster.Core.Tuning;
using static GameBooster.Core.Tests.FakeProcessSource;

namespace GameBooster.Core.Tests;

public class TweakSessionTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), "gb-session-" + Guid.NewGuid() + ".json");
    public void Dispose() => File.Delete(_path);

    /// <summary>Records applied values; state is the list of values to undo.</summary>
    private sealed class FakeTweak : ITweak
    {
        private readonly List<string> _changes = new();
        public FakeTweak(string id, List<string> log) { Id = id; Log = log; }
        public string Id { get; }
        public string DisplayName => Id;
        public List<string> Log { get; }
        public bool Throw { get; init; }

        public TweakResult Apply(TweakContext c)
        {
            if (Throw) throw new InvalidOperationException("boom");
            _changes.Add("apply");
            Log.Add($"{Id}:apply");
            return new(Id, true, "ok");
        }

        public TweakResult? OnGameProcess(ProcessInfo g)
        {
            _changes.Add($"game{g.Pid}");
            return new(Id, true, "game");
        }

        public JsonElement? CaptureState() =>
            _changes.Count == 0 ? null : JsonSerializer.SerializeToElement(_changes);

        public TweakResult Revert(JsonElement state)
        {
            Log.Add($"{Id}:revert:{string.Join(",", state.Deserialize<List<string>>()!)}");
            return new(Id, true, "reverted");
        }
    }

    private static TweakContext Ctx() => new(new AppConfig(), Array.Empty<Policy.Classification>());

    [Fact]
    public void Apply_Then_Revert_InReverseOrder()
    {
        var log = new List<string>();
        var a = new FakeTweak("a", log);
        var b = new FakeTweak("b", log);
        var s = new TweakSession(_path, new[] { a, b });

        s.ApplyAll(Ctx(), new[] { a, b });
        Assert.True(s.HasPending);
        s.RevertAll();

        Assert.Equal(new[] { "a:apply", "b:apply", "b:revert:apply", "a:revert:apply" }, log);
        Assert.False(s.HasPending);
        Assert.False(File.Exists(_path));
    }

    [Fact]
    public void FailingTweak_IsReported_OthersContinue()
    {
        var log = new List<string>();
        var bad = new FakeTweak("bad", log) { Throw = true };
        var ok = new FakeTweak("ok", log);
        var results = new TweakSession(_path, new[] { bad, ok }).ApplyAll(Ctx(), new[] { bad, ok });

        Assert.True(results[0].IsWarning);
        Assert.Contains("ok:apply", log);
    }

    [Fact]
    public void Crash_Recovery_RevertsFromFile()
    {
        var log1 = new List<string>();
        var first = new FakeTweak("a", log1);
        new TweakSession(_path, new[] { first }).ApplyAll(Ctx(), new[] { first });
        // process "crashes" here; a new instance starts
        var log2 = new List<string>();
        var restarted = new TweakSession(_path, new[] { new FakeTweak("a", log2) });

        Assert.True(restarted.HasPending);
        restarted.RevertAll();
        Assert.Equal(new[] { "a:revert:apply" }, log2);
    }

    [Fact]
    public void GameProcess_UpdatesPersistedState()
    {
        var log = new List<string>();
        var a = new FakeTweak("a", log);
        var s = new TweakSession(_path, new[] { a });
        s.ApplyAll(Ctx(), new[] { a });
        s.OnGameProcess(P(42, "game.exe"));

        var log2 = new List<string>();
        new TweakSession(_path, new[] { new FakeTweak("a", log2) }).RevertAll();
        Assert.Equal(new[] { "a:revert:apply,game42" }, log2);
    }

    [Fact]
    public void UnknownId_InFile_IsDropped()
    {
        File.WriteAllText(_path, "[{\"Id\":\"gone\",\"State\":1}]");
        var s = new TweakSession(_path, Array.Empty<ITweak>());
        Assert.True(s.HasPending);
        Assert.Empty(s.RevertAll());
        Assert.False(s.HasPending);
    }
}
