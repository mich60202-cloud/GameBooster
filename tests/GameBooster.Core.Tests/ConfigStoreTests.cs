using GameBooster.Core.Config;

namespace GameBooster.Core.Tests;

public class ConfigStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "gb-test-" + Guid.NewGuid());

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void Load_WhenMissing_WritesDefaults()
    {
        var store = new ConfigStore(Path.Combine(_dir, "config.json"));
        var config = store.Load();

        Assert.True(File.Exists(store.FilePath));
        Assert.Contains("Discord", config.ProtectedNames);
        Assert.Equal(3, config.GracefulTimeoutSeconds);
    }

    [Fact]
    public void SaveThenLoad_RoundTrips()
    {
        var store = new ConfigStore(Path.Combine(_dir, "config.json"));
        var config = new AppConfig { GameExes = { "game.exe" }, CountdownSeconds = 5, RestoreOnExit = false };
        store.Save(config);

        var loaded = store.Load();
        Assert.Equal(new[] { "game.exe" }, loaded.GameExes);
        Assert.Equal(5, loaded.CountdownSeconds);
        Assert.False(loaded.RestoreOnExit);
    }

    [Fact]
    public void Load_OldVersion_MergesNewProtectedDefaults_Once()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "config.json");
        File.WriteAllText(path, "{ \"ProtectedNames\": [\"Discord\", \"hyp\"] }");

        var loaded = new ConfigStore(path).Load();
        Assert.Equal(AppConfig.CurrentVersion, loaded.ConfigVersion);
        Assert.Contains("HoYoPlay", loaded.ProtectedNames);
        Assert.Single(loaded.ProtectedNames, n => n.Equals("hyp", StringComparison.OrdinalIgnoreCase));

        loaded.ProtectedNames.Remove("HoYoPlay");
        new ConfigStore(path).Save(loaded);
        Assert.DoesNotContain("HoYoPlay", new ConfigStore(path).Load().ProtectedNames); // user removal sticks
    }

    [Fact]
    public void Load_ToleratesCommentsAndNullLists()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "config.json");
        File.WriteAllText(path, "{ // comment\n \"ConfigVersion\": 2, \"GameExes\": null, \"ProtectedNames\": [\"x\"], }");

        var loaded = new ConfigStore(path).Load();
        Assert.Empty(loaded.GameExes);
        Assert.Equal(new[] { "x" }, loaded.ProtectedNames);
    }
}
