using System.Text.Json;
using GameBooster.Core.Native;

namespace GameBooster.Core.Tuning;

/// <summary>
/// Stops background download services (Windows Update, BITS) while gaming and restarts
/// only the ones it stopped. Needs administrator rights; skipped otherwise.
/// Windows may trigger-start Windows Update again on its own; that is acceptable.
/// </summary>
public sealed class ServicePauseTweak : ITweak
{
    internal static readonly string[] Services = { "wuauserv", "BITS" };
    private readonly IServiceControl _services;
    private readonly List<string> _stopped = new();

    public ServicePauseTweak(IServiceControl services) => _services = services;

    public string Id => "services";
    public string DisplayName => "背景下載";

    public TweakResult Apply(TweakContext context)
    {
        _stopped.Clear();
        if (!_services.IsElevated)
            return new(DisplayName, false, "需要系統管理員身分才能暫停 Windows Update，略過");

        foreach (var s in Services)
            if (_services.IsRunning(s) && _services.Stop(s))
                _stopped.Add(s);

        return _stopped.Count > 0
            ? new(DisplayName, true, "已暫停 Windows Update 背景下載")
            : new(DisplayName, false, "沒有進行中的背景下載");
    }

    public JsonElement? CaptureState() => _stopped.Count == 0 ? null : JsonSerializer.SerializeToElement(_stopped);

    public TweakResult Revert(JsonElement state)
    {
        _stopped.Clear();
        var names = state.Deserialize<List<string>>() ?? new();
        var failed = names.Where(n => !_services.Start(n)).ToList();
        return failed.Count == 0
            ? new(DisplayName, names.Count > 0, "已恢復 Windows Update")
            : new(DisplayName, false, $"無法重新啟動服務：{string.Join("、", failed)}（重新開機後會自動恢復）", true);
    }
}
