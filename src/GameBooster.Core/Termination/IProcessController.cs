using GameBooster.Core.Processes;

namespace GameBooster.Core.Termination;

public enum AliveState { Alive, Exited, AccessDenied }

public enum KillResult { Killed, AlreadyExited, Failed }

/// <summary>Low-level process operations. Every call verifies Pid + start time to avoid hitting a reused PID.</summary>
public interface IProcessController
{
    AliveState GetState(ProcessInfo p);

    /// <summary>Posts WM_CLOSE to the process's top-level windows. Returns false if it has none.</summary>
    bool RequestClose(ProcessInfo p);

    KillResult Kill(ProcessInfo p, out string? error);
}
