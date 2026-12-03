using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using GameBooster.Core.Processes;
using static GameBooster.Core.Native.Win32;

namespace GameBooster.Core.Native;

public static class PriorityClass
{
    public const int Idle = 0x40;
    public const int BelowNormal = 0x4000;
    public const int Normal = 0x20;
    public const int AboveNormal = 0x8000;
    public const int High = 0x80;
    public const int Realtime = 0x100;
}

/// <summary>Process priority operations; all verify Pid + start time first.</summary>
public interface IPriorityApi
{
    int? GetPriority(ProcessInfo p);
    bool SetPriority(ProcessInfo p, int priorityClass);

    /// <summary>Opts the process out of EcoQoS / power throttling (keeps it off efficiency cores).</summary>
    bool DisablePowerThrottling(ProcessInfo p);
}

[SupportedOSPlatform("windows")]
public sealed class WindowsPriorityApi : IPriorityApi
{
    private const uint PROCESS_SET_INFORMATION = 0x0200;
    private const int ProcessPowerThrottling = 4;
    private const uint PROCESS_POWER_THROTTLING_EXECUTION_SPEED = 0x1;

    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESS_POWER_THROTTLING_STATE
    {
        public uint Version;
        public uint ControlMask;
        public uint StateMask;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint GetPriorityClass(IntPtr hProcess);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetPriorityClass(IntPtr hProcess, uint priorityClass);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetProcessInformation(IntPtr hProcess, int infoClass, ref PROCESS_POWER_THROTTLING_STATE info, int size);

    public int? GetPriority(ProcessInfo p) =>
        With(p, PROCESS_QUERY_LIMITED_INFORMATION, h =>
        {
            var c = GetPriorityClass(h);
            return c == 0 ? (int?)null : (int)c;
        });

    public bool SetPriority(ProcessInfo p, int priorityClass) =>
        With(p, PROCESS_SET_INFORMATION | PROCESS_QUERY_LIMITED_INFORMATION,
            h => (bool?)SetPriorityClass(h, (uint)priorityClass)) ?? false;

    public bool DisablePowerThrottling(ProcessInfo p) =>
        With(p, PROCESS_SET_INFORMATION | PROCESS_QUERY_LIMITED_INFORMATION, h =>
        {
            var s = new PROCESS_POWER_THROTTLING_STATE
            {
                Version = 1, ControlMask = PROCESS_POWER_THROTTLING_EXECUTION_SPEED, StateMask = 0,
            };
            return (bool?)SetProcessInformation(h, ProcessPowerThrottling, ref s, Marshal.SizeOf<PROCESS_POWER_THROTTLING_STATE>());
        }) ?? false;

    private static T? With<T>(ProcessInfo p, uint access, Func<IntPtr, T?> action)
    {
        var h = OpenProcess(access, false, (uint)p.Pid);
        if (h == IntPtr.Zero) return default;
        try
        {
            if (p.StartTimeUtcTicks != 0 &&
                (!GetProcessTimes(h, out var created, out _, out _, out _) ||
                 DateTime.FromFileTimeUtc(created).Ticks != p.StartTimeUtcTicks))
                return default;
            return action(h);
        }
        finally
        {
            CloseHandle(h);
        }
    }
}
