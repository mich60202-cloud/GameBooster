namespace GameBooster.Core.Processes;

/// <summary>Snapshot of one process. Fields that could not be read (access denied) are null/false/0.</summary>
/// <param name="Name">Executable file name as reported by the OS, e.g. "chrome.exe".</param>
/// <param name="StartTimeUtcTicks">Creation time; used with Pid to detect PID reuse. 0 if unknown.</param>
public sealed record ProcessInfo(
    int Pid,
    int ParentPid,
    string Name,
    string? ExePath,
    string? CommandLine,
    int SessionId,
    bool IsCurrentUser,
    bool HasMainWindow,
    long WorkingSetBytes,
    long StartTimeUtcTicks = 0);

public interface IProcessSource
{
    IReadOnlyList<ProcessInfo> Snapshot();
}
