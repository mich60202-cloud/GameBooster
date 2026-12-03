using GameBooster.Core.Native;

namespace GameBooster.Core.Tests;

internal sealed class FakeRegistry : IRegistry
{
    public Dictionary<(Hive, string, string), object> Values { get; } = new();
    public int Writes { get; private set; }

    public object? Get(Hive hive, string key, string name) =>
        Values.TryGetValue((hive, key.ToLowerInvariant(), name.ToLowerInvariant()), out var v) ? v : null;

    public void Set(Hive hive, string key, string name, object value) =>
        Values[(hive, key.ToLowerInvariant(), name.ToLowerInvariant())] = value;

    public void SetString(Hive hive, string key, string name, string value) { Writes++; Set(hive, key, name, value); }
    public void SetDword(Hive hive, string key, string name, int value) { Writes++; Set(hive, key, name, value); }
}
