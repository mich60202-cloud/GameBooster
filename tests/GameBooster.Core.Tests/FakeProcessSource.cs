using GameBooster.Core.Processes;

namespace GameBooster.Core.Tests;

internal sealed class FakeProcessSource : IProcessSource
{
    public List<ProcessInfo> Processes { get; } = new();
    public IReadOnlyList<ProcessInfo> Snapshot() => Processes.ToList();

    /// <summary>User-session process with sensible defaults.</summary>
    public static ProcessInfo P(int pid, string name, int parent = 1, bool window = true, int session = 1,
        bool currentUser = true, string? path = null, long ws = 100L << 20) =>
        new(pid, parent, name, path ?? $@"C:\Apps\{name}", null, session, currentUser, window, ws, 1000 + pid);
}
