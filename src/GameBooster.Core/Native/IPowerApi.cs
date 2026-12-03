using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace GameBooster.Core.Native;

public interface IPowerApi
{
    Guid? GetActiveScheme();
    bool SetActiveScheme(Guid scheme);

    /// <summary>Windows 10/11 "power mode" slider overlay; null if unsupported.</summary>
    Guid? GetOverlay();
    bool SetOverlay(Guid overlay);

    /// <summary>True on battery, false on AC, null if unknown (desktop / no battery info).</summary>
    bool? IsOnBattery();
}

public static class PowerGuids
{
    public static readonly Guid Balanced = new("381b4222-f694-41f0-9685-ff5bb260df2e");
    public static readonly Guid HighPerformance = new("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
    public static readonly Guid UltimatePerformance = new("e9a42b02-d5df-448d-aa00-03f14749eb61");
    public static readonly Guid OverlayBestPerformance = new("ded574b5-45a0-4f42-8737-46345c09c238");
}

[SupportedOSPlatform("windows")]
public sealed class WindowsPowerApi : IPowerApi
{
    [DllImport("powrprof.dll")]
    private static extern uint PowerGetActiveScheme(IntPtr userRoot, out IntPtr activePolicyGuid);

    [DllImport("powrprof.dll")]
    private static extern uint PowerSetActiveScheme(IntPtr userRoot, ref Guid schemeGuid);

    // Undocumented but exported since Windows 10 1709; used by the Settings app's power-mode slider.
    [DllImport("powrprof.dll")]
    private static extern uint PowerGetActualOverlayScheme(out Guid overlay);

    [DllImport("powrprof.dll")]
    private static extern uint PowerSetActiveOverlayScheme(Guid overlay);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr mem);

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS status);

    public Guid? GetActiveScheme()
    {
        if (PowerGetActiveScheme(IntPtr.Zero, out var ptr) != 0 || ptr == IntPtr.Zero) return null;
        try
        {
            return Marshal.PtrToStructure<Guid>(ptr);
        }
        finally
        {
            LocalFree(ptr);
        }
    }

    public bool SetActiveScheme(Guid scheme) => PowerSetActiveScheme(IntPtr.Zero, ref scheme) == 0;

    public Guid? GetOverlay()
    {
        try
        {
            return PowerGetActualOverlayScheme(out var g) == 0 ? g : null;
        }
        catch (EntryPointNotFoundException)
        {
            return null;
        }
    }

    public bool SetOverlay(Guid overlay)
    {
        try
        {
            return PowerSetActiveOverlayScheme(overlay) == 0;
        }
        catch (EntryPointNotFoundException)
        {
            return false;
        }
    }

    public bool? IsOnBattery()
    {
        if (!GetSystemPowerStatus(out var s)) return null;
        // BatteryFlag 128 = no system battery; ACLineStatus 255 = unknown.
        if (s.BatteryFlag == 128 || s.ACLineStatus == 255) return null;
        return s.ACLineStatus == 0;
    }
}
