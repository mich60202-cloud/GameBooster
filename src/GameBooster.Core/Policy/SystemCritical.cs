namespace GameBooster.Core.Policy;

/// <summary>Processes that must never be closed: killing them crashes the desktop, input, audio or security.</summary>
internal static class SystemCritical
{
    public static readonly HashSet<string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        // Kernel / session
        "System", "Idle", "Registry", "Secure System", "Memory Compression", "smss", "csrss", "wininit",
        "winlogon", "services", "lsass", "LsaIso", "svchost", "fontdrvhost", "LogonUI", "LockApp",
        // Desktop shell
        "dwm", "explorer", "sihost", "taskhostw", "ShellExperienceHost", "StartMenuExperienceHost",
        "ShellHost", "SearchHost", "SearchApp", "SearchUI", "ApplicationFrameHost", "RuntimeBroker",
        "dllhost", "conhost", "OpenConsole", "backgroundTaskHost", "UserOOBEBroker", "SystemSettingsBroker",
        "rdpclip", "WUDFHost", "WmiPrvSE", "spoolsv",
        // Input / IME (Chinese input!)
        "ctfmon", "TextInputHost", "ChsIME", "ChtIME", "InputPersonalization", "TabTip",
        // Audio
        "audiodg",
        // Security
        "MsMpEng", "NisSrv", "MpDefenderCoreService", "SecurityHealthService", "SecurityHealthSystray",
        "smartscreen", "SgrmBroker", "SecHealthUI",
    };
}
