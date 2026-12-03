using GameBooster.Core.Restore;
using static GameBooster.Core.Tests.FakeProcessSource;

namespace GameBooster.Core.Tests;

public class RestoreJournalTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), "gb-restore-" + Guid.NewGuid() + ".json");

    public void Dispose() => File.Delete(_path);

    private sealed class RecordingLauncher : IAppLauncher
    {
        public List<RestoreEntry> Launched { get; } = new();
        public void Launch(RestoreEntry entry)
        {
            if (entry.Name == "bad.exe") throw new InvalidOperationException("nope");
            Launched.Add(entry);
        }
    }

    [Fact]
    public void Record_KeepsRoots_SkipsChildren_DedupesByPath()
    {
        var j = new RestoreJournal(_path);
        j.Record(new[]
        {
            P(10, "chrome.exe", parent: 700, path: @"C:\Chrome\chrome.exe") with { CommandLine = "\"C:\\Chrome\\chrome.exe\" --profile=1" },
            P(11, "chrome.exe", parent: 10, window: false, path: @"C:\Chrome\chrome.exe"),
            P(12, "OneDrive.exe", parent: 700, window: false, path: @"C:\OD\OneDrive.exe") with { CommandLine = @"C:\OD\OneDrive.exe /background" },
            P(13, "chrome.exe", parent: 700, path: @"c:\chrome\CHROME.exe"),
            P(14, "nopath.exe", parent: 700) with { ExePath = null },
        });

        Assert.Equal(2, j.Entries.Count);
        Assert.Equal("--profile=1", j.Entries.Single(e => e.Name == "chrome.exe").Arguments);
        Assert.Equal("/background", j.Entries.Single(e => e.Name == "OneDrive.exe").Arguments);
    }

    [Fact]
    public void Record_SkipsHelperComponents_AndRemembersWindowState()
    {
        var j = new RestoreJournal(_path);
        j.Record(new[]
        {
            P(20, "msedgewebview2.exe", parent: 600, path: @"C:\Edge\msedgewebview2.exe"),
            P(21, "OneDrive.exe", parent: 700, window: false, path: @"C:\OD\OneDrive.exe"),
            P(22, "notepad.exe", parent: 700, path: @"C:\Win
otepad.exe"),
        });

        Assert.DoesNotContain(j.Entries, e => e.Name == "msedgewebview2.exe");
        Assert.False(j.Entries.Single(e => e.Name == "OneDrive.exe").HadWindow);
        Assert.True(j.Entries.Single(e => e.Name == "notepad.exe").HadWindow);
    }

    [Fact]
    public void RelaunchAll_OnlySelected_ButClearsEverything()
    {
        var j = new RestoreJournal(_path);
        j.Record(new[] { P(1, "a.exe", parent: 700), P(2, "b.exe", parent: 700) });
        var launcher = new RecordingLauncher();

        j.RelaunchAll(launcher, j.Entries.Where(e => e.Name == "b.exe"));

        Assert.Equal(new[] { "b.exe" }, launcher.Launched.Select(e => e.Name));
        Assert.Empty(j.Entries);
    }

    [Fact]
    public void OldJournalFormat_WithoutHadWindow_Loads()
    {
        File.WriteAllText(_path, "[{\"ExePath\":\"C:\\\\a.exe\",\"Arguments\":\"\",\"Name\":\"a.exe\"}]");
        var e = Assert.Single(new RestoreJournal(_path).Entries);
        Assert.True(e.HadWindow);
    }

    [Fact]
    public void Journal_PersistsAcrossInstances()
    {
        new RestoreJournal(_path).Record(new[] { P(10, "a.exe") });
        Assert.Single(new RestoreJournal(_path).Entries);
    }

    [Fact]
    public void RelaunchAll_ReportsFailures_AndClears()
    {
        var j = new RestoreJournal(_path);
        j.Record(new[] { P(1, "a.exe", parent: 700), P(2, "bad.exe", parent: 700) });
        var launcher = new RecordingLauncher();

        var results = j.RelaunchAll(launcher);

        Assert.Single(launcher.Launched);
        Assert.Contains(results, r => !r.Success && r.Error == "nope");
        Assert.Empty(j.Entries);
        Assert.Empty(new RestoreJournal(_path).Entries);
    }

    [Fact]
    public void CorruptFile_StartsEmpty()
    {
        File.WriteAllText(_path, "{not json");
        Assert.Empty(new RestoreJournal(_path).Entries);
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("app.exe", "")]
    [InlineData("app.exe -x  y", "-x  y")]
    [InlineData("\"C:\\Program Files\\a.exe\" --flag", "--flag")]
    [InlineData("\"C:\\a.exe\"", "")]
    public void ExtractArguments_Works(string? cmd, string expected) =>
        Assert.Equal(expected, RestoreJournal.ExtractArguments(cmd));
}
