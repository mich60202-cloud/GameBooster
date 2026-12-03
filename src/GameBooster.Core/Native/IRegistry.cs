using System.Runtime.Versioning;
using Microsoft.Win32;

namespace GameBooster.Core.Native;

public enum Hive { CurrentUser, LocalMachine }

public interface IRegistry
{
    object? Get(Hive hive, string key, string name);
    void SetString(Hive hive, string key, string name, string value);
    void SetDword(Hive hive, string key, string name, int value);
}

[SupportedOSPlatform("windows")]
public sealed class WindowsRegistry : IRegistry
{
    private static RegistryKey Root(Hive hive) => hive == Hive.CurrentUser ? Registry.CurrentUser : Registry.LocalMachine;

    public object? Get(Hive hive, string key, string name)
    {
        using var k = Root(hive).OpenSubKey(key);
        return k?.GetValue(name);
    }

    public void SetString(Hive hive, string key, string name, string value)
    {
        using var k = Root(hive).CreateSubKey(key, writable: true);
        k.SetValue(name, value, RegistryValueKind.String);
    }

    public void SetDword(Hive hive, string key, string name, int value)
    {
        using var k = Root(hive).CreateSubKey(key, writable: true);
        k.SetValue(name, value, RegistryValueKind.DWord);
    }
}
