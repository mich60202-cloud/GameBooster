using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using GameBooster.Core.Policy;
using GameBooster.Core.Processes;
using static GameBooster.Core.Native.Win32;

namespace GameBooster.Core.Memory;

public sealed record TrimReport(int TrimmedProcesses, long TrimmedBytesEstimate, bool StandbyPurged, string? StandbyMessage);

/// <summary>
/// Frees RAM without closing anything:
///  - EmptyWorkingSet on surviving non-game, non-system user processes (e.g. Discord, Steam);
///  - optionally purges the standby list (file cache), which needs administrator rights.
/// No-op on non-Windows platforms.
/// </summary>
public static class MemoryTrimmer
{
    /// <summary>Which survivors to trim: protected user apps, never the game or system-critical processes.</summary>
    public static IEnumerable<ProcessInfo> SelectTrimCandidates(IEnumerable<Classification> classified) =>
        classified
            .Where(c => c.Verdict == Verdict.Protected && c.Process.IsCurrentUser && c.Process.SessionId > 0)
            .Where(c => !SystemCritical.Names.Contains(KillPolicy.NormalizeName(c.Process.Name)))
            .Select(c => c.Process);

    public static TrimReport Run(IEnumerable<ProcessInfo> trimCandidates, bool purgeStandby)
    {
        if (!OperatingSystem.IsWindows()) return new(0, 0, false, "非 Windows 平台，略過");

        int count = 0;
        long bytes = 0;
        foreach (var p in trimCandidates)
        {
            if (TrimOne(p))
            {
                count++;
                bytes += p.WorkingSetBytes;
            }
        }

        bool purged = false;
        string? msg = null;
        if (purgeStandby) purged = TryPurgeStandbyList(out msg);
        return new(count, bytes, purged, msg);
    }

    [SupportedOSPlatform("windows")]
    private static bool TrimOne(ProcessInfo p)
    {
        var h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION | PROCESS_SET_QUOTA, false, (uint)p.Pid);
        if (h == IntPtr.Zero) return false;
        try
        {
            if (p.StartTimeUtcTicks != 0 &&
                (!GetProcessTimes(h, out var created, out _, out _, out _) ||
                 DateTime.FromFileTimeUtc(created).Ticks != p.StartTimeUtcTicks))
                return false;
            return EmptyWorkingSet(h);
        }
        finally
        {
            CloseHandle(h);
        }
    }

    // ---- standby list purge ----

    private const int SystemMemoryListInformation = 80;
    private const int MemoryPurgeStandbyList = 4;
    private const uint TOKEN_ADJUST_PRIVILEGES = 0x0020;
    private const uint SE_PRIVILEGE_ENABLED = 0x2;
    private const int ERROR_NOT_ALL_ASSIGNED = 1300;

    [StructLayout(LayoutKind.Sequential)]
    private struct TOKEN_PRIVILEGES
    {
        public uint PrivilegeCount;
        public long Luid;
        public uint Attributes;
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool LookupPrivilegeValueW(string? systemName, string name, out long luid);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool AdjustTokenPrivileges(IntPtr token, bool disableAll, ref TOKEN_PRIVILEGES newState, int bufferLength, IntPtr prev, IntPtr retLen);

    [DllImport("ntdll.dll")]
    private static extern int NtSetSystemInformation(int infoClass, ref int info, int length);

    [SupportedOSPlatform("windows")]
    internal static bool TryPurgeStandbyList(out string? message)
    {
        if (!OpenProcessToken(GetCurrentProcess(), TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, out var token))
        {
            message = "無法開啟權杖";
            return false;
        }
        try
        {
            if (!LookupPrivilegeValueW(null, "SeProfileSingleProcessPrivilege", out var luid))
            {
                message = "找不到 SeProfileSingleProcessPrivilege";
                return false;
            }
            var tp = new TOKEN_PRIVILEGES { PrivilegeCount = 1, Luid = luid, Attributes = SE_PRIVILEGE_ENABLED };
            if (!AdjustTokenPrivileges(token, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero) ||
                Marshal.GetLastWin32Error() == ERROR_NOT_ALL_ASSIGNED)
            {
                message = "需要以系統管理員身分執行才能清除待命記憶體";
                return false;
            }
            int cmd = MemoryPurgeStandbyList;
            var status = NtSetSystemInformation(SystemMemoryListInformation, ref cmd, sizeof(int));
            message = status == 0 ? null : $"清除待命記憶體失敗 (NTSTATUS 0x{status:X8})";
            return status == 0;
        }
        finally
        {
            CloseHandle(token);
        }
    }
}

public static class MemoryStatus
{
    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX buffer);

    /// <summary>(available, total) physical bytes, or (0, 0) if unavailable.</summary>
    public static (long Available, long Total) GetPhysical()
    {
        if (!OperatingSystem.IsWindows()) return (0, 0);
        var m = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        return GlobalMemoryStatusEx(ref m) ? ((long)m.ullAvailPhys, (long)m.ullTotalPhys) : (0, 0);
    }
}
