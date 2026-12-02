using GameBooster.Core.Config;
using GameBooster.Core.Processes;

namespace GameBooster.Core.Policy;

public enum Verdict { Protected, Game, Target }

public sealed record Classification(ProcessInfo Process, Verdict Verdict, string Reason);

/// <summary>
/// Decides which processes may be closed. Rules are evaluated in order; first match wins:
/// 1. kernel / session 0 / other sessions  2. other users  3. system-critical names
/// 4. game + descendants  5. this app + ancestors  6. AlwaysKill  7. user-protected  8. everything else = Target.
/// </summary>
public sealed class KillPolicy
{
    private readonly int _selfPid;
    private readonly HashSet<string> _gameNames = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _gamePaths = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _protected;
    private readonly HashSet<string> _alwaysKill;

    public KillPolicy(AppConfig config, int selfPid)
    {
        _selfPid = selfPid;
        foreach (var g in config.GameExes.Where(s => !string.IsNullOrWhiteSpace(s)))
        {
            var t = g.Trim().Trim('"');
            if (t.Contains('\\') || t.Contains('/')) _gamePaths.Add(NormalizePath(t));
            else _gameNames.Add(NormalizeName(t));
        }
        _protected = ToNameSet(config.ProtectedNames);
        _alwaysKill = ToNameSet(config.AlwaysKillNames);
    }

    public IReadOnlyList<Classification> Classify(IReadOnlyList<ProcessInfo> snapshot)
    {
        var byPid = new Dictionary<int, ProcessInfo>();
        foreach (var p in snapshot) byPid.TryAdd(p.Pid, p);

        int? selfSession = byPid.TryGetValue(_selfPid, out var self) ? self.SessionId : null;
        var gameTree = Descendants(snapshot, snapshot.Where(IsGame).Select(p => p.Pid));
        var selfChain = Ancestors(byPid, _selfPid);

        var result = new List<Classification>(snapshot.Count);
        foreach (var p in snapshot)
            result.Add(ClassifyOne(p, selfSession, gameTree, selfChain));
        return result;
    }

    private Classification ClassifyOne(ProcessInfo p, int? selfSession, HashSet<int> gameTree, HashSet<int> selfChain)
    {
        var name = NormalizeName(p.Name);

        if (p.Pid <= 4 || p.SessionId <= 0)
            return new(p, Verdict.Protected, "系統服務（Session 0）");
        if (selfSession is int sess && p.SessionId != sess)
            return new(p, Verdict.Protected, "其他登入工作階段");
        if (!p.IsCurrentUser)
            return new(p, Verdict.Protected, "不屬於目前使用者");
        if (SystemCritical.Names.Contains(name))
            return new(p, Verdict.Protected, "系統關鍵程式");
        if (gameTree.Contains(p.Pid))
            return new(p, Verdict.Game, IsGame(p) ? "遊戲" : "遊戲的子程式");
        if (selfChain.Contains(p.Pid))
            return new(p, Verdict.Protected, p.Pid == _selfPid ? "GameBooster 本身" : "GameBooster 的上層程式");
        if (_gameNames.Contains(name))
            return new(p, Verdict.Game, "遊戲");
        if (_alwaysKill.Contains(name))
            return new(p, Verdict.Target, "永遠關閉清單");
        if (_protected.Contains(name))
            return new(p, Verdict.Protected, "使用者保護清單");
        return new(p, Verdict.Target, "背景/一般程式");
    }

    private bool IsGame(ProcessInfo p) =>
        _gameNames.Contains(NormalizeName(p.Name)) ||
        (p.ExePath is not null && _gamePaths.Contains(NormalizePath(p.ExePath)));

    /// <summary>Roots plus all descendants. A child must not predate its parent (guards PID reuse).</summary>
    internal static HashSet<int> Descendants(IReadOnlyList<ProcessInfo> snapshot, IEnumerable<int> roots)
    {
        var children = snapshot.Where(p => p.ParentPid != p.Pid).ToLookup(p => p.ParentPid);
        var byPid = snapshot.GroupBy(p => p.Pid).ToDictionary(g => g.Key, g => g.First());
        var set = new HashSet<int>();
        var stack = new Stack<int>(roots);
        while (stack.Count > 0)
        {
            var pid = stack.Pop();
            if (!set.Add(pid)) continue;
            var parentStart = byPid.TryGetValue(pid, out var parent) ? parent.StartTimeUtcTicks : 0;
            foreach (var c in children[pid])
                if (parentStart == 0 || c.StartTimeUtcTicks == 0 || c.StartTimeUtcTicks >= parentStart)
                    stack.Push(c.Pid);
        }
        return set;
    }

    /// <summary>The process and its live ancestor chain (stops at PID reuse or cycles).</summary>
    internal static HashSet<int> Ancestors(IReadOnlyDictionary<int, ProcessInfo> byPid, int pid)
    {
        var set = new HashSet<int> { pid };
        while (byPid.TryGetValue(pid, out var cur) && byPid.TryGetValue(cur.ParentPid, out var parent))
        {
            if (parent.StartTimeUtcTicks != 0 && cur.StartTimeUtcTicks != 0 && parent.StartTimeUtcTicks > cur.StartTimeUtcTicks)
                break; // parent PID was reused by a newer process
            if (!set.Add(parent.Pid)) break;
            pid = parent.Pid;
        }
        return set;
    }

    public static string NormalizeName(string name)
    {
        var n = Path.GetFileName(name.Trim().Replace('/', '\\').Split('\\').Last());
        return n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? n[..^4] : n;
    }

    private static string NormalizePath(string path) => path.Trim().Trim('"').Replace('/', '\\');

    private static HashSet<string> ToNameSet(IEnumerable<string> names) =>
        new(names.Where(s => !string.IsNullOrWhiteSpace(s)).Select(NormalizeName), StringComparer.OrdinalIgnoreCase);
}
