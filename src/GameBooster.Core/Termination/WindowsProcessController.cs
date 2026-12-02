using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using GameBooster.Core.Processes;
using static GameBooster.Core.Native.Win32;

namespace GameBooster.Core.Termination;

[SupportedOSPlatform("windows")]
public sealed class WindowsProcessController : IProcessController
{
    private const uint WAIT_TIMEOUT = 0x102;
    private const int ERROR_ACCESS_DENIED = 5;

    public AliveState GetState(ProcessInfo p)
    {
        var h = OpenProcess(SYNCHRONIZE | PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)p.Pid);
        if (h == IntPtr.Zero)
            return Marshal.GetLastWin32Error() == ERROR_ACCESS_DENIED ? AliveState.AccessDenied : AliveState.Exited;
        try
        {
            if (!SameProcess(h, p)) return AliveState.Exited;
            return WaitForSingleObject(h, 0) == WAIT_TIMEOUT ? AliveState.Alive : AliveState.Exited;
        }
        finally
        {
            CloseHandle(h);
        }
    }

    public bool RequestClose(ProcessInfo p)
    {
        if (GetState(p) != AliveState.Alive) return false;
        if (!TopLevelWindows.ByProcess().TryGetValue(p.Pid, out var windows)) return false;
        var any = false;
        foreach (var w in windows) any |= PostMessageW(w, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
        return any;
    }

    public KillResult Kill(ProcessInfo p, out string? error)
    {
        error = null;
        var h = OpenProcess(PROCESS_TERMINATE | SYNCHRONIZE | PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)p.Pid);
        if (h == IntPtr.Zero)
        {
            var code = Marshal.GetLastWin32Error();
            if (code == ERROR_ACCESS_DENIED)
            {
                error = "權限不足";
                return KillResult.Failed;
            }
            return KillResult.AlreadyExited;
        }
        try
        {
            if (!SameProcess(h, p) || WaitForSingleObject(h, 0) != WAIT_TIMEOUT) return KillResult.AlreadyExited;
            if (!TerminateProcess(h, 1))
            {
                error = $"TerminateProcess 失敗 (Win32 錯誤 {Marshal.GetLastWin32Error()})";
                return KillResult.Failed;
            }
            WaitForSingleObject(h, 2000);
            return KillResult.Killed;
        }
        finally
        {
            CloseHandle(h);
        }
    }

    /// <summary>Same PID and same creation time as the snapshot (handle stays valid, so no TOCTOU).</summary>
    private static bool SameProcess(IntPtr h, ProcessInfo p)
    {
        if (p.StartTimeUtcTicks == 0) return true;
        return GetProcessTimes(h, out var created, out _, out _, out _)
               && DateTime.FromFileTimeUtc(created).Ticks == p.StartTimeUtcTicks;
    }
}
