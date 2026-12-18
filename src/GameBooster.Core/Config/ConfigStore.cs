using System.Text.Json;

namespace GameBooster.Core.Config;

public sealed class ConfigStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public string FilePath { get; }

    public ConfigStore(string? filePath = null)
    {
        FilePath = filePath ?? Path.Combine(AppDataDirectory, "config.json");
    }

    public static string AppDataDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GameBooster");

    /// <summary>Loads config; writes and returns defaults when the file does not exist.</summary>
    public AppConfig Load()
    {
        if (!File.Exists(FilePath))
        {
            var defaults = new AppConfig { ConfigVersion = AppConfig.CurrentVersion };
            Save(defaults);
            return defaults;
        }

        var json = File.ReadAllText(FilePath);
        var config = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions) ?? new AppConfig();
        config.GameExes ??= new();
        config.ProtectedNames ??= new();
        config.AlwaysKillNames ??= new();
        config.BerserkServices ??= AppConfig.DefaultBerserkServices();
        if (config.ConfigVersion < AppConfig.CurrentVersion)
        {
            Migrate(config);
            Save(config);
        }
        return config;
    }

    private static void Migrate(AppConfig config)
    {
        for (var v = config.ConfigVersion + 1; v <= AppConfig.CurrentVersion; v++)
            if (AppConfig.ProtectedAddedInVersion.TryGetValue(v, out var names))
                foreach (var n in names)
                    if (!config.ProtectedNames.Contains(n, StringComparer.OrdinalIgnoreCase))
                        config.ProtectedNames.Add(n);
        config.ConfigVersion = AppConfig.CurrentVersion;
    }

    public void Save(AppConfig config)
    {
        var dir = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(config, JsonOptions));
        File.Move(tmp, FilePath, overwrite: true);
    }
}
