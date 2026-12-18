using System.Text.Json;
using GameBooster.Core.Config;
using GameBooster.Core.Policy;
using GameBooster.Core.Processes;

namespace GameBooster.Core.Tuning;

/// <param name="Classified">Snapshot classification at the moment game mode was entered.</param>
/// <param name="Berserk">Berserk mode: also stop non-essential services and guard memory.</param>
public sealed record TweakContext(AppConfig Config, IReadOnlyList<Classification> Classified, bool Berserk = false)
{
    public IEnumerable<ProcessInfo> GameProcesses =>
        Classified.Where(c => c.Verdict == Verdict.Game).Select(c => c.Process);
}

public sealed record TweakResult(string TweakName, bool Changed, string Message, bool IsWarning = false);

/// <summary>
/// One reversible system adjustment applied while game mode is active.
/// The undo information is exposed via <see cref="CaptureState"/> so it can be persisted
/// and replayed by <see cref="Revert"/> even after a crash or reboot.
/// </summary>
public interface ITweak
{
    /// <summary>Stable id used as the key in session.json.</summary>
    string Id { get; }

    string DisplayName { get; }

    TweakResult Apply(TweakContext context);

    /// <summary>Called by the game watcher when a new game process appears. Returns null if nothing changed.</summary>
    TweakResult? OnGameProcess(ProcessInfo game) => null;

    /// <summary>Undo information for everything changed so far, or null if nothing needs reverting.</summary>
    JsonElement? CaptureState();

    /// <summary>Undo using state from <see cref="CaptureState"/> (possibly from a previous run).</summary>
    TweakResult Revert(JsonElement state);
}
