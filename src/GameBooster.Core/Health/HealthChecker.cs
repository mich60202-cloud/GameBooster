using GameBooster.Core.Native;

namespace GameBooster.Core.Health;

public enum HealthStatus { Ok, Warning, Unknown }

public sealed record HealthItem(
    string Id, string Title, HealthStatus Status, string Detail,
    bool CanFix, bool NeedsAdmin = false, bool NeedsReboot = false);

/// <summary>
/// Checks Windows settings that commonly cost FPS on gaming laptops and fixes them on request.
/// Fixes are permanent (not reverted) and only applied when the user clicks "fix".
/// </summary>
public sealed class HealthChecker
{
    internal const string GameBarKey = @"Software\Microsoft\GameBar";
    internal const string GameDvrKey = @"Software\Microsoft\Windows\CurrentVersion\GameDVR";
    internal const string GraphicsDriversKey = @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers";

    private readonly IRegistry _registry;
    private readonly IPowerApi _power;
    private readonly Func<bool> _isElevated;

    public HealthChecker(IRegistry registry, IPowerApi power, Func<bool> isElevated)
    {
        _registry = registry;
        _power = power;
        _isElevated = isElevated;
    }

    public IReadOnlyList<HealthItem> CheckAll() => new[] { PowerSource(), GameMode(), BackgroundRecording(), Hags() };

    /// <summary>Applies the fix for one item. Returns a user-facing message.</summary>
    public string Fix(string id)
    {
        switch (id)
        {
            case "game-mode":
                _registry.SetDword(Hive.CurrentUser, GameBarKey, "AutoGameModeEnabled", 1);
                return "已開啟遊戲模式";
            case "background-recording":
                _registry.SetDword(Hive.CurrentUser, GameDvrKey, "HistoricalCaptureEnabled", 0);
                return "已關閉 Xbox 背景錄影";
            case "hags":
                if (!_isElevated()) return "需要以系統管理員身分執行 GameBooster 才能修改";
                _registry.SetDword(Hive.LocalMachine, GraphicsDriversKey, "HwSchMode", 2);
                return "已開啟硬體加速 GPU 排程，重新開機後生效";
            default:
                return "此項目無法自動修正";
        }
    }

    private HealthItem PowerSource() => _power.IsOnBattery() switch
    {
        true => new("power-source", "電源", HealthStatus.Warning,
            "目前使用電池。NVIDIA 筆電用電池時顯示卡功耗會被大幅限制，玩遊戲請插電。", false),
        false => new("power-source", "電源", HealthStatus.Ok, "已插電", false),
        _ => new("power-source", "電源", HealthStatus.Unknown, "無法偵測（桌機或不支援）", false),
    };

    private HealthItem GameMode()
    {
        // Missing value means Windows default (on).
        var v = _registry.Get(Hive.CurrentUser, GameBarKey, "AutoGameModeEnabled") as int?;
        return v == 0
            ? new("game-mode", "Windows 遊戲模式", HealthStatus.Warning, "已關閉。開啟後 Windows 會在遊戲時減少背景活動。", true)
            : new("game-mode", "Windows 遊戲模式", HealthStatus.Ok, "已開啟", false);
    }

    private HealthItem BackgroundRecording()
    {
        var v = _registry.Get(Hive.CurrentUser, GameDvrKey, "HistoricalCaptureEnabled") as int?;
        return v == 1
            ? new("background-recording", "Xbox 背景錄影", HealthStatus.Warning,
                "已開啟。會持續錄下最近的遊戲畫面，明顯消耗顯示卡效能。", true)
            : new("background-recording", "Xbox 背景錄影", HealthStatus.Ok, "已關閉", false);
    }

    private HealthItem Hags()
    {
        var v = _registry.Get(Hive.LocalMachine, GraphicsDriversKey, "HwSchMode") as int?;
        return v switch
        {
            2 => new("hags", "硬體加速 GPU 排程", HealthStatus.Ok, "已開啟", false),
            1 => new("hags", "硬體加速 GPU 排程", HealthStatus.Warning,
                "已關閉。開啟後可降低延遲、讓幀率更穩定（GTX 10 系列以上）。", true, NeedsAdmin: true, NeedsReboot: true),
            _ => new("hags", "硬體加速 GPU 排程", HealthStatus.Unknown,
                "未設定，可能是顯示卡或驅動不支援。可嘗試開啟。", true, NeedsAdmin: true, NeedsReboot: true),
        };
    }
}
