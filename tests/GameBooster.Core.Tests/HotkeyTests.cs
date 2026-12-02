using GameBooster.Core.Config;

namespace GameBooster.Core.Tests;

public class HotkeyTests
{
    [Theory]
    [InlineData("Ctrl+Alt+G", HotkeyModifiers.Ctrl | HotkeyModifiers.Alt, 'G')]
    [InlineData("shift + win + 5", HotkeyModifiers.Shift | HotkeyModifiers.Win, '5')]
    [InlineData("Ctrl+F12", HotkeyModifiers.Ctrl, 0x7B)]
    [InlineData("Alt+Pause", HotkeyModifiers.Alt, 0x13)]
    public void Parses(string text, HotkeyModifiers mods, uint vk)
    {
        Assert.True(Hotkey.TryParse(text, out var h));
        Assert.Equal(mods, h.Modifiers);
        Assert.Equal(vk, h.VirtualKey);
    }

    [Theory]
    [InlineData("")]
    [InlineData("G")]
    [InlineData("Ctrl+Alt")]
    [InlineData("Ctrl+G+H")]
    [InlineData("Ctrl+F25")]
    [InlineData("Ctrl+Banana")]
    public void Rejects(string text) => Assert.False(Hotkey.TryParse(text, out _));
}
