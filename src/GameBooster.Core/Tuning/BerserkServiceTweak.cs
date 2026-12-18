using System.Text.Json;
using GameBooster.Core.Native;

namespace GameBooster.Core.Tuning;

/// <summary>
/// Berserk mode only: stops the allow-listed non-essential services that are running
/// and restarts exactly those on revert. Services with running dependents are skipped,
/// because stopping them would silently stop other services too.
/// </summary>
public sealed class BerserkServiceTweak : ITweak
{
    private readonly IServiceControl _services;
    private readonly List<string> _stopped = new();

    public BerserkServiceTweak(IServiceControl services) => _services = services;

    public string Id => "berserk-services";
    public string DisplayName => "系統服務";

    public TweakResult Apply(TweakContext context)
    {
        _stopped.Clear();
        if (!context.Berserk) return new(DisplayName, false, "");
        if (!_services.IsElevated)
            return new(DisplayName, false, "需要系統管理員身分才能停止系統服務，略過", true);

        var skipped = new List<string>();
        foreach (var name in context.Config.BerserkServices.Where(n => !string.IsNullOrWhiteSpace(n))
                     .Select(n => n.Trim()).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!_services.IsRunning(name)) continue;
            if (_services.HasRunningDependents(name) || !_services.Stop(name))
            {
                skipped.Add(name);
                continue;
            }
            _stopped.Add(name);
        }

        var msg = _stopped.Count > 0 ? $"已暫停 {_stopped.Count} 個系統服務" : "沒有需要暫停的系統服務";
        if (skipped.Count > 0) msg += $"（{string.Join("、", skipped)} 無法停止，略過）";
        return new(DisplayName, _stopped.Count > 0, msg);
    }

    public JsonElement? CaptureState() => _stopped.Count == 0 ? null : JsonSerializer.SerializeToElement(_stopped);

    public TweakResult Revert(JsonElement state)
    {
        _stopped.Clear();
        var names = state.Deserialize<List<string>>() ?? new();
        // Restart in reverse order of stopping.
        var failed = Enumerable.Reverse(names).Where(n => !_services.Start(n)).ToList();
        return failed.Count == 0
            ? new(DisplayName, names.Count > 0, $"已恢復 {names.Count} 個系統服務")
            : new(DisplayName, false, $"無法重新啟動：{string.Join("、", failed)}（重新開機後會自動恢復）", true);
    }
}
