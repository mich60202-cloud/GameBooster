using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using GameBooster.Core.Native;
using static GameBooster.Core.Native.Win32;

namespace GameBooster.Core.Processes;

[SupportedOSPlatform("windows")]
public sealed class WindowsProcessSource : IProcessSource
{
    public IReadOnlyList<ProcessInfo> Snapshot()
    {
        var windowPids = TopLevelWindows.ByProcess();
        var result = new List<ProcessInfo>();

        using var userSid = TokenSid.ForCurrentProcess();

        var snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
        if (snap == INVALID_HANDLE_VALUE) return result;
        try
        {
            var entry = new PROCESSENTRY32W { dwSize = (uint)Marshal.SizeOf<PROCESSENTRY32W>() };
            if (!Process32FirstW(snap, ref entry)) return result;
            do
            {
                result.Add(Read(entry, userSid, windowPids));
            } while (Process32NextW(snap, ref entry));
        }
        finally
        {
            CloseHandle(snap);
        }
        return result;
    }

    private static ProcessInfo Read(PROCESSENTRY32W entry, TokenSid? userSid, IReadOnlyDictionary<int, List<IntPtr>> windowPids)
    {
        var pid = entry.th32ProcessID;
        int session = ProcessIdToSessionId(pid, out var s) ? (int)s : -1;

        string? exePath = null, cmdLine = null;
        bool isCurrentUser = false;
        long workingSet = 0, startTicks = 0;

        var h = pid == 0 ? IntPtr.Zero : OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (h != IntPtr.Zero)
        {
            try
            {
                exePath = QueryImagePath(h);
                cmdLine = QueryCommandLine(h);
                if (userSid is not null)
                {
                    using var sid = TokenSid.ForProcess(h);
                    isCurrentUser = sid is not null && EqualSid(sid.Sid, userSid.Sid);
                }
                if (GetProcessMemoryInfo(h, out var mem, (uint)Marshal.SizeOf<PROCESS_MEMORY_COUNTERS>()))
                    workingSet = (long)mem.WorkingSetSize;
                if (GetProcessTimes(h, out var created, out _, out _, out _) && created > 0)
                    startTicks = DateTime.FromFileTimeUtc(created).Ticks;
            }
            finally
            {
                CloseHandle(h);
            }
        }

        return new ProcessInfo(
            Pid: (int)pid,
            ParentPid: (int)entry.th32ParentProcessID,
            Name: entry.szExeFile,
            ExePath: exePath,
            CommandLine: cmdLine,
            SessionId: session,
            IsCurrentUser: isCurrentUser,
            HasMainWindow: windowPids.ContainsKey((int)pid),
            WorkingSetBytes: workingSet,
            StartTimeUtcTicks: startTicks);
    }

    private static string? QueryImagePath(IntPtr h)
    {
        var sb = new StringBuilder(1024);
        uint size = (uint)sb.Capacity;
        return QueryFullProcessImageNameW(h, 0, sb, ref size) ? sb.ToString() : null;
    }

    private static string? QueryCommandLine(IntPtr h)
    {
        // ProcessCommandLineInformation (Win 8.1+) returns a UNICODE_STRING followed by its buffer.
        NtQueryInformationProcess(h, ProcessCommandLineInformation, IntPtr.Zero, 0, out var needed);
        if (needed <= 0 || needed > 1 << 20) return null;
        var buf = Marshal.AllocHGlobal(needed);
        try
        {
            if (NtQueryInformationProcess(h, ProcessCommandLineInformation, buf, needed, out _) != 0) return null;
            var us = Marshal.PtrToStructure<UNICODE_STRING>(buf);
            return us.Buffer == IntPtr.Zero ? null : Marshal.PtrToStringUni(us.Buffer, us.Length / 2);
        }
        finally
        {
            Marshal.FreeHGlobal(buf);
        }
    }
}

/// <summary>Visible, unowned, titled top-level windows grouped by owning PID.</summary>
[SupportedOSPlatform("windows")]
internal static class TopLevelWindows
{
    public static IReadOnlyDictionary<int, List<IntPtr>> ByProcess()
    {
        var map = new Dictionary<int, List<IntPtr>>();
        EnumWindows((hWnd, _) =>
        {
            if (IsWindowVisible(hWnd) && GetWindow(hWnd, GW_OWNER) == IntPtr.Zero && GetWindowTextLengthW(hWnd) > 0)
            {
                GetWindowThreadProcessId(hWnd, out var pid);
                if (!map.TryGetValue((int)pid, out var list)) map[(int)pid] = list = new();
                list.Add(hWnd);
            }
            return true;
        }, IntPtr.Zero);
        return map;
    }
}

/// <summary>Owns a TOKEN_USER buffer; <see cref="Sid"/> points inside it.</summary>
[SupportedOSPlatform("windows")]
internal sealed class TokenSid : IDisposable
{
    private IntPtr _buffer;
    public IntPtr Sid { get; }

    private TokenSid(IntPtr buffer)
    {
        _buffer = buffer;
        Sid = Marshal.ReadIntPtr(buffer); // TOKEN_USER.User.Sid
    }

    public static TokenSid? ForCurrentProcess() => ForProcess(GetCurrentProcess());

    public static TokenSid? ForProcess(IntPtr process)
    {
        if (!OpenProcessToken(process, TOKEN_QUERY, out var token)) return null;
        try
        {
            GetTokenInformation(token, TokenUser, IntPtr.Zero, 0, out var len);
            if (len <= 0) return null;
            var buf = Marshal.AllocHGlobal(len);
            if (!GetTokenInformation(token, TokenUser, buf, len, out _))
            {
                Marshal.FreeHGlobal(buf);
                return null;
            }
            return new TokenSid(buf);
        }
        finally
        {
            CloseHandle(token);
        }
    }

    public void Dispose()
    {
        if (_buffer != IntPtr.Zero) Marshal.FreeHGlobal(_buffer);
        _buffer = IntPtr.Zero;
    }
}
