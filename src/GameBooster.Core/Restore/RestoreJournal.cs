using System.Diagnostics;
using System.Text.Json;
using GameBooster.Core.Processes;

namespace GameBooster.Core.Restore;

public sealed record RestoreEntry(string ExePath, string Arguments, string Name);

public sealed record RelaunchResult(RestoreEntry Entry, bool Success, string? Error);

public interface IAppLauncher
{
    void Launch(RestoreEntry entry);
}

public sealed class ShellLauncher : IAppLauncher
{
    public void Launch(RestoreEntry entry)
    {
        var psi = new ProcessStartInfo(entry.ExePath, entry.Arguments)
        {
            UseShellExecute = true,
            WorkingDirectory = Path.GetDirectoryName(entry.ExePath) ?? "",
        };
        Process.Start(psi)?.Dispose();
    }
}

/// <summary>
/// Remembers apps closed by game mode so they can be relaunched. Persisted to disk so a crash
/// or reboot of GameBooster does not lose the list.
/// Only "root" processes are recorded (parent was not closed too) so helper children
/// (browser renderers, crash handlers) are not launched twice.
/// </summary>
public sealed class RestoreJournal
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _filePath;
    private readonly List<RestoreEntry> _entries;

    public RestoreJournal(string filePath)
    {
        _filePath = filePath;
        _entries = LoadFile(filePath);
    }

    public IReadOnlyList<RestoreEntry> Entries => _entries;

    public void Record(IReadOnlyCollection<ProcessInfo> closed)
    {
        var closedPids = closed.Select(p => p.Pid).ToHashSet();
        foreach (var p in closed.OrderBy(p => p.StartTimeUtcTicks))
        {
            if (string.IsNullOrEmpty(p.ExePath) || (p.ParentPid != p.Pid && closedPids.Contains(p.ParentPid))) continue;
            if (_entries.Any(e => string.Equals(e.ExePath, p.ExePath, StringComparison.OrdinalIgnoreCase))) continue;
            _entries.Add(new RestoreEntry(p.ExePath, ExtractArguments(p.CommandLine), p.Name));
        }
        Save();
    }

    /// <summary>Relaunches all entries, then clears the journal (failures are reported, not retried).</summary>
    public IReadOnlyList<RelaunchResult> RelaunchAll(IAppLauncher launcher)
    {
        var results = new List<RelaunchResult>();
        foreach (var e in _entries)
        {
            try
            {
                launcher.Launch(e);
                results.Add(new(e, true, null));
            }
            catch (Exception ex)
            {
                results.Add(new(e, false, ex.Message));
            }
        }
        Clear();
        return results;
    }

    public void Clear()
    {
        _entries.Clear();
        Save();
    }

    /// <summary>Strips the executable (quoted or not) from a Windows command line.</summary>
    internal static string ExtractArguments(string? commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine)) return "";
        var s = commandLine.TrimStart();
        int end;
        if (s.StartsWith('"'))
        {
            var close = s.IndexOf('"', 1);
            end = close < 0 ? s.Length : close + 1;
        }
        else
        {
            var space = s.IndexOf(' ');
            end = space < 0 ? s.Length : space;
        }
        return s[end..].Trim();
    }

    private void Save()
    {
        var dir = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(_filePath, JsonSerializer.Serialize(_entries, JsonOptions));
    }

    private static List<RestoreEntry> LoadFile(string path)
    {
        try
        {
            return File.Exists(path)
                ? JsonSerializer.Deserialize<List<RestoreEntry>>(File.ReadAllText(path)) ?? new()
                : new();
        }
        catch (JsonException)
        {
            return new();
        }
    }
}
