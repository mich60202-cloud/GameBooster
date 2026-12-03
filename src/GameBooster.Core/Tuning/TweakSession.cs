using System.Text.Json;

namespace GameBooster.Core.Tuning;

/// <summary>
/// Applies tweaks in order, persists their undo state to disk after every change,
/// and reverts them in reverse order. Pending state survives crashes and reboots.
/// </summary>
public sealed class TweakSession
{
    private sealed record Entry(string Id, JsonElement State);

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _filePath;
    private readonly Dictionary<string, ITweak> _known;
    private readonly List<ITweak> _active = new();
    private readonly object _lock = new();

    public TweakSession(string filePath, IEnumerable<ITweak> allTweaks)
    {
        _filePath = filePath;
        _known = allTweaks.ToDictionary(t => t.Id);
    }

    public bool HasPending
    {
        get
        {
            lock (_lock) return Load().Count > 0;
        }
    }

    public IReadOnlyList<TweakResult> ApplyAll(TweakContext context, IEnumerable<ITweak> enabled)
    {
        var results = new List<TweakResult>();
        lock (_lock)
        {
            foreach (var tweak in enabled)
            {
                if (!_active.Contains(tweak)) _active.Add(tweak);
                try
                {
                    results.Add(tweak.Apply(context));
                }
                catch (Exception ex)
                {
                    results.Add(new(tweak.DisplayName, false, $"失敗：{ex.Message}", IsWarning: true));
                }
                Persist(); // after each step, so a crash mid-way still leaves undo info
            }
        }
        return results;
    }

    /// <summary>Forwards a newly seen game process to active tweaks and persists any change.</summary>
    public IReadOnlyList<TweakResult> OnGameProcess(Processes.ProcessInfo game)
    {
        var results = new List<TweakResult>();
        lock (_lock)
        {
            foreach (var tweak in _active)
            {
                try
                {
                    if (tweak.OnGameProcess(game) is { } r) results.Add(r);
                }
                catch (Exception ex)
                {
                    results.Add(new(tweak.DisplayName, false, $"失敗：{ex.Message}", IsWarning: true));
                }
            }
            if (results.Count > 0) Persist();
        }
        return results;
    }

    /// <summary>Reverts everything recorded on disk (this run or a previous one), newest first.</summary>
    public IReadOnlyList<TweakResult> RevertAll()
    {
        var results = new List<TweakResult>();
        lock (_lock)
        {
            if (_active.Count > 0) Persist();
            var entries = Load();
            for (var i = entries.Count - 1; i >= 0; i--)
            {
                var e = entries[i];
                if (_known.TryGetValue(e.Id, out var tweak))
                {
                    try
                    {
                        results.Add(tweak.Revert(e.State));
                    }
                    catch (Exception ex)
                    {
                        results.Add(new(tweak.DisplayName, false, $"還原失敗：{ex.Message}", IsWarning: true));
                    }
                }
                entries.RemoveAt(i);
                Save(entries);
            }
            _active.Clear();
        }
        return results;
    }

    private void Persist()
    {
        var entries = new List<Entry>();
        // Keep entries from a previous unreverted run for tweaks not active now.
        foreach (var old in Load())
            if (!_active.Any(t => t.Id == old.Id)) entries.Add(old);
        foreach (var t in _active)
            if (t.CaptureState() is { } s) entries.Add(new(t.Id, s));
        Save(entries);
    }

    private List<Entry> Load()
    {
        try
        {
            return File.Exists(_filePath)
                ? JsonSerializer.Deserialize<List<Entry>>(File.ReadAllText(_filePath)) ?? new()
                : new();
        }
        catch (JsonException)
        {
            return new();
        }
    }

    private void Save(List<Entry> entries)
    {
        if (entries.Count == 0)
        {
            if (File.Exists(_filePath)) File.Delete(_filePath);
            return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        var tmp = _filePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(entries, JsonOptions));
        File.Move(tmp, _filePath, overwrite: true);
    }
}
