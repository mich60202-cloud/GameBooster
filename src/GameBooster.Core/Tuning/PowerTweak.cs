using System.Text.Json;
using GameBooster.Core.Native;

namespace GameBooster.Core.Tuning;

/// <summary>
/// Switches to maximum performance while gaming:
///  - on the Balanced plan, moves the Windows "power mode" slider to Best performance;
///  - otherwise switches to the High performance plan.
/// Also warns when running on battery (NVIDIA laptop GPUs are heavily power-limited on battery).
/// </summary>
public sealed class PowerTweak : ITweak
{
    private sealed record State(string Kind, Guid Original);

    private readonly IPowerApi _power;
    private State? _state;

    public PowerTweak(IPowerApi power) => _power = power;

    public string Id => "power";
    public string DisplayName => "電源";

    public TweakResult Apply(TweakContext context)
    {
        _state = null;
        var batteryNote = _power.IsOnBattery() == true ? "；⚠ 目前使用電池，顯示卡效能會大幅受限，建議插電" : "";
        var warn = batteryNote.Length > 0;

        var scheme = _power.GetActiveScheme();
        var overlay = _power.GetOverlay();

        if (scheme == PowerGuids.HighPerformance || scheme == PowerGuids.UltimatePerformance)
            return new(DisplayName, false, "已是高效能電源計畫" + batteryNote, warn);

        if (scheme == PowerGuids.Balanced && overlay is Guid currentOverlay)
        {
            if (currentOverlay == PowerGuids.OverlayBestPerformance)
                return new(DisplayName, false, "電源模式已是最佳效能" + batteryNote, warn);
            if (_power.SetOverlay(PowerGuids.OverlayBestPerformance))
            {
                _state = new("overlay", currentOverlay);
                return new(DisplayName, true, "電源模式：最佳效能" + batteryNote, warn);
            }
        }

        if (scheme is Guid original && _power.SetActiveScheme(PowerGuids.HighPerformance))
        {
            _state = new("scheme", original);
            return new(DisplayName, true, "電源計畫：高效能" + batteryNote, warn);
        }

        return new(DisplayName, false, "此電腦不支援切換電源模式，略過" + batteryNote, true);
    }

    public JsonElement? CaptureState() => _state is null ? null : JsonSerializer.SerializeToElement(_state);

    public TweakResult Revert(JsonElement state)
    {
        _state = null;
        var s = state.Deserialize<State>();
        if (s is null) return new(DisplayName, false, "");
        var ok = s.Kind == "overlay" ? _power.SetOverlay(s.Original) : _power.SetActiveScheme(s.Original);
        return new(DisplayName, ok, ok ? "已還原電源設定" : "電源設定還原失敗，請到 Windows 設定手動調整", !ok);
    }
}
