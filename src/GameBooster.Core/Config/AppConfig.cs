namespace GameBooster.Core.Config;

public sealed class AppConfig
{
    public const int CurrentVersion = 3;

    /// <summary>Schema version; older files get new defaults merged in on load.</summary>
    public int ConfigVersion { get; set; }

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

    // ---- v2 performance tweaks ----

    /// <summary>Set Windows graphics preference of game executables to the discrete GPU.</summary>
    public bool PreferDiscreteGpu { get; set; } = true;

    /// <summary>Switch power mode / plan to maximum performance while gaming.</summary>
    public bool BoostPower { get; set; } = true;

    /// <summary>Raise game priority to High and opt it out of power throttling.</summary>
    public bool BoostGamePriority { get; set; } = true;

    /// <summary>Lower surviving background apps to Below normal (voice / recording apps excluded).</summary>
    public bool LowerBackgroundPriority { get; set; } = true;

    /// <summary>Stop Windows Update and BITS while gaming (requires administrator).</summary>
    public bool PauseBackgroundDownloads { get; set; } = true;

    /// <summary>Protected names added in each config version, merged into older config files.</summary>
    internal static readonly Dictionary<int, string[]> ProtectedAddedInVersion = new()
    {
        [2] = new[] { "HYP", "HYPHelper", "HoYoPlay" },
    };

    // ---- v3 berserk mode ----

    /// <summary>Services stopped in berserk mode (allow-list; anything else is never touched).</summary>
    public List<string> BerserkServices { get; set; } = DefaultBerserkServices();

    /// <summary>Berserk memory guard purges the standby list when available RAM drops below this.</summary>
    public int BerserkLowMemoryMB { get; set; } = 1024;

    public static List<string> DefaultBerserkServices() => new()
    {
        "WSearch", "SysMain", "DiagTrack", "dmwappushservice", "WerSvc",
        "wuauserv", "BITS", "DoSvc", "Spooler", "MapsBroker",
        "edgeupdate", "edgeupdatem", "gupdate", "gupdatem",
        "DSAService", "DSAUpdateService", "LenovoVantageService", "ImControllerService",
    };

    public static List<string> DefaultProtectedNames() => new()
    {
        // Voice / chat
        "Discord",
        // Launchers
        "HYP", "HYPHelper", "HoYoPlay",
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
