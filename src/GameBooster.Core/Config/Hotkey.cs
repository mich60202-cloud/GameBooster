namespace GameBooster.Core.Config;

[Flags]
public enum HotkeyModifiers : uint { None = 0, Alt = 1, Ctrl = 2, Shift = 4, Win = 8 }

/// <summary>Parses "Ctrl+Alt+G" into Win32 RegisterHotKey modifiers and a virtual-key code.</summary>
public readonly record struct Hotkey(HotkeyModifiers Modifiers, uint VirtualKey)
{
    public static bool TryParse(string? text, out Hotkey hotkey)
    {
        hotkey = default;
        if (string.IsNullOrWhiteSpace(text)) return false;

        var mods = HotkeyModifiers.None;
        uint? vk = null;
        foreach (var raw in text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            switch (raw.ToUpperInvariant())
            {
                case "CTRL": case "CONTROL": mods |= HotkeyModifiers.Ctrl; continue;
                case "ALT": mods |= HotkeyModifiers.Alt; continue;
                case "SHIFT": mods |= HotkeyModifiers.Shift; continue;
                case "WIN": mods |= HotkeyModifiers.Win; continue;
            }
            if (vk is not null) return false; // only one non-modifier key
            vk = KeyCode(raw.ToUpperInvariant());
            if (vk is null) return false;
        }
        if (vk is null || mods == HotkeyModifiers.None) return false;
        hotkey = new(mods, vk.Value);
        return true;
    }

    private static uint? KeyCode(string k)
    {
        if (k.Length == 1 && (char.IsAsciiLetterUpper(k[0]) || char.IsAsciiDigit(k[0]))) return k[0];
        if (k.Length >= 2 && k[0] == 'F' && int.TryParse(k[1..], out var f) && f is >= 1 and <= 24) return (uint)(0x70 + f - 1);
        return k switch
        {
            "HOME" => 0x24, "END" => 0x23, "INSERT" => 0x2D, "DELETE" => 0x2E,
            "PAUSE" => 0x13, "SCROLLLOCK" => 0x91, "PAGEUP" => 0x21, "PAGEDOWN" => 0x22,
            _ => null,
        };
    }
}
