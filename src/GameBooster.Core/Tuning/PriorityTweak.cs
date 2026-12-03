using System.Text.Json;
using GameBooster.Core.Memory;
using GameBooster.Core.Native;
using GameBooster.Core.Policy;
using GameBooster.Core.Processes;

namespace GameBooster.Core.Tuning;

/// <summary>
/// Game → High priority and opted out of power throttling (EcoQoS);
/// surviving background user apps → Below normal. Original priorities are restored on revert.
/// Voice chat and recording apps are left alone so audio / capture don't stutter.
/// </summary>
public sealed class PriorityTweak : ITweak
{
    public sealed record Entry(int Pid, long StartTicks, string Name, int Original);

    /// <summary>Never lowered: voice / streaming apps that must keep real-time behaviour.</summary>
    internal static readonly HashSet<string> NeverLower = new(StringComparer.OrdinalIgnoreCase)
    {
        "Discord", "obs64", "obs32", "TeamSpeak", "ts3client_win64", "Mumble", "Zoom", "Teams", "ms-teams",
        "Spotify", "nvcontainer", "NVIDIA Overlay", "NVIDIA Share", "nvsphelper64",
    };

    private readonly IPriorityApi _api;
    private readonly List<Entry> _entries = new();
    private readonly HashSet<(int, long)> _boostedGames = new();
    private bool _boostGame = true;

    public PriorityTweak(IPriorityApi api) => _api = api;

    public string Id => "priority";
    public string DisplayName => "CPU 優先順序";

    public TweakResult Apply(TweakContext context)
    {
        _entries.Clear();
        _boostedGames.Clear();
        _boostGame = context.Config.BoostGamePriority;
        var games = context.GameProcesses.Count(p => BoostGame(p));

        var lowered = 0;
        if (context.Config.LowerBackgroundPriority)
        {
            foreach (var p in MemoryTrimmer.SelectTrimCandidates(context.Classified))
            {
                if (NeverLower.Contains(KillPolicy.NormalizeName(p.Name))) continue;
                if (_api.GetPriority(p) != PriorityClass.Normal) continue; // respect custom settings
                if (_api.SetPriority(p, PriorityClass.BelowNormal))
                {
                    _entries.Add(new(p.Pid, p.StartTimeUtcTicks, p.Name, PriorityClass.Normal));
                    lowered++;
                }
            }
        }

        var parts = new List<string>();
        if (games > 0) parts.Add("遊戲：高");
        if (lowered > 0) parts.Add($"背景程式 {lowered} 個：低於標準");
        return parts.Count > 0
            ? new(DisplayName, true, string.Join("，", parts))
            : new(DisplayName, false, "遊戲未執行，啟動後會自動提高優先順序");
    }

    public TweakResult? OnGameProcess(ProcessInfo game) =>
        BoostGame(game) ? new(DisplayName, true, $"{game.Name} 優先順序：高") : null;

    private bool BoostGame(ProcessInfo p)
    {
        if (!_boostGame || !_boostedGames.Add((p.Pid, p.StartTimeUtcTicks))) return false;
        _api.DisablePowerThrottling(p);
        var current = _api.GetPriority(p);
        if (current is null or PriorityClass.High or PriorityClass.Realtime) return false;
        if (!_api.SetPriority(p, PriorityClass.High)) return false;
        _entries.Add(new(p.Pid, p.StartTimeUtcTicks, p.Name, current.Value));
        return true;
    }

    public JsonElement? CaptureState() => _entries.Count == 0 ? null : JsonSerializer.SerializeToElement(_entries);

    public TweakResult Revert(JsonElement state)
    {
        _entries.Clear();
        _boostedGames.Clear();
        var entries = state.Deserialize<List<Entry>>() ?? new();
        var restored = 0;
        foreach (var e in entries)
        {
            // Build a minimal ProcessInfo; the API verifies pid + start time before touching it.
            var p = new ProcessInfo(e.Pid, 0, e.Name, null, null, 1, true, false, 0, e.StartTicks);
            if (_api.SetPriority(p, e.Original)) restored++;
        }
        return new(DisplayName, restored > 0, restored > 0 ? $"已還原 {restored} 個程式的優先順序" : "");
    }
}
