using System.Text.Json;
using GameBooster.Core.Native;
using GameBooster.Core.Processes;

namespace GameBooster.Core.Tuning;

/// <summary>
/// Sets Windows "Graphics settings → High performance" for game executables
/// (HKCU\Software\Microsoft\DirectX\UserGpuPreferences, "GpuPreference=2;").
/// This is a permanent per-user preference, so nothing is reverted. Takes effect on the next game launch.
/// </summary>
public sealed class GpuPreferenceTweak : ITweak
{
    internal const string Key = @"Software\Microsoft\DirectX\UserGpuPreferences";
    private readonly IRegistry _registry;
    private readonly HashSet<string> _seen = new(StringComparer.OrdinalIgnoreCase);

    public GpuPreferenceTweak(IRegistry registry) => _registry = registry;

    public string Id => "gpu-preference";
    public string DisplayName => "獨立顯示卡";

    public TweakResult Apply(TweakContext context)
    {
        _seen.Clear();
        var paths = context.GameProcesses.Select(p => p.ExePath)
            .Concat(context.Config.GameExes.Where(g => g.Contains('\\') || g.Contains('/')))
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => p!.Trim().Trim('"').Replace('/', '\\'))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (paths.Count == 0)
            return new(DisplayName, false, "遊戲未執行且設定中沒有完整路徑，略過（遊戲啟動後會自動設定）");

        var changed = paths.Where(EnsureHighPerformance).Select(Path.GetFileName).ToList();
        return changed.Count > 0
            ? new(DisplayName, true, $"已將 {string.Join("、", changed)} 設為使用獨顯，下次啟動遊戲生效")
            : new(DisplayName, false, "遊戲已設定使用獨顯");
    }

    public TweakResult? OnGameProcess(ProcessInfo game)
    {
        if (game.ExePath is null || !EnsureHighPerformance(game.ExePath)) return null;
        return new(DisplayName, true, $"已將 {game.Name} 設為使用獨顯，請重新啟動遊戲才會生效", IsWarning: true);
    }

    /// <summary>Returns true if the registry was changed.</summary>
    internal bool EnsureHighPerformance(string exePath)
    {
        if (!_seen.Add(exePath)) return false;
        var current = _registry.Get(Hive.CurrentUser, Key, exePath) as string;
        var fields = Parse(current);
        if (fields.TryGetValue("GpuPreference", out var v) && v == "2") return false;
        fields["GpuPreference"] = "2";
        _registry.SetString(Hive.CurrentUser, Key, exePath, Serialize(fields));
        return true;
    }

    internal static Dictionary<string, string> Parse(string? data)
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in (data ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var eq = part.IndexOf('=');
            if (eq > 0) d[part[..eq]] = part[(eq + 1)..];
        }
        return d;
    }

    internal static string Serialize(Dictionary<string, string> fields) =>
        string.Concat(fields.Select(kv => $"{kv.Key}={kv.Value};"));

    public JsonElement? CaptureState() => null;

    public TweakResult Revert(JsonElement state) => new(DisplayName, false, "");
}
