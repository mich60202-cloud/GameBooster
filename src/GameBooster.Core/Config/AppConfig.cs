namespace GameBooster.Core.Config;

public sealed class AppConfig
{
    /// <summary>Global hotkey, e.g. "Ctrl+Alt+G".</summary>
    public string Hotkey { get; set; } = "Ctrl+Alt+G";

    /// <summary>Game executables: file name ("eldenring.exe") or full path.</summary>
    public List<string> GameExes { get; set; } = new();

    /// <summary>Seconds to wait after a polite close request before force-killing.</summary>
    public int GracefulTimeoutSeconds { get; set; } = 3;

    /// <summary>Countdown before closing; pressing the hotkey again cancels.</summary>
    public int CountdownSeconds { get; set; } = 3;

    /// <summary>User-protected process names (never closed).</summary>
    public List<string> ProtectedNames { get; set; } = DefaultProtectedNames();

    /// <summary>Names always closed, unless system-critical.</summary>
    public List<string> AlwaysKillNames { get; set; } = new();

    /// <summary>Relaunch closed apps when leaving game mode.</summary>
    public bool RestoreOnExit { get; set; } = true;

    /// <summary>Trim working sets of remaining background processes.</summary>
    public bool TrimMemory { get; set; } = true;

    /// <summary>Purge the standby list (requires administrator).</summary>
    public bool PurgeStandbyList { get; set; } = true;

    public static List<string> DefaultProtectedNames() => new()
    {
        // Voice / chat
        "Discord",
        // Launchers
        "steam", "steamwebhelper", "steamservice", "EpicGamesLauncher", "EpicWebHelper",
        "Battle.net", "Agent", "EADesktop", "EABackgroundService", "UbisoftConnect", "upc",
        "RiotClientServices", "RiotClientUx", "vgtray",
        // GPU / overlay / driver panels
        "nvcontainer", "NVIDIA Overlay", "NVIDIA Share", "nvsphelper64", "NVDisplay.Container",
        "RadeonSoftware", "AMDRSServ", "amdow", "atieclxx", "atiesrxx",
        "RtkAudUService64", "RAVBg64", "Nahimic", "WavesSvc64",
        // Recording / streaming
        "obs64", "obs32",
    };
}
