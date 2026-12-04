using ToolBox.Services;

namespace ToolBox.Tests;

public class HotkeyParserTests
{
    const uint Alt = 0x1, Ctrl = 0x2, Shift = 0x4, Win = 0x8, NoRepeat = 0x4000;

    [Theory]
    [InlineData("Ctrl+Alt+T", Ctrl | Alt, 0x54u)]
    [InlineData("ctrl + alt + t", Ctrl | Alt, 0x54u)]
    [InlineData("Ctrl+Alt+1", Ctrl | Alt, 0x31u)]
    [InlineData("Ctrl+Alt+0", Ctrl | Alt, 0x30u)]
    [InlineData("Ctrl+Alt+6", Ctrl | Alt, 0x36u)]   // inte (Key)6 = Return
    [InlineData("Win+Shift+F5", Win | Shift, 0x74u)]
    [InlineData("Ctrl+Shift+Space", Ctrl | Shift, 0x20u)]
    public void Valid_hotkeys_parse(string text, uint mods, uint vk)
    {
        var p = HotkeyParser.Parse(text);
        Assert.NotNull(p);
        Assert.Equal(mods | NoRepeat, p.Value.Modifiers);
        Assert.Equal(vk, p.Value.Vk);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("T")]
    [InlineData("Shift+T")]          // bara Shift skulle stjäla vanligt skrivande
    [InlineData("Ctrl+A+B")]         // två huvudtangenter
    [InlineData("Ctrl+Alt")]         // ingen huvudtangent
    [InlineData("Ctrl+Alt+99")]      // tal tolkas inte som enumvärden
    [InlineData("Ctrl+Alt+-1")]
    [InlineData("Ctrl+Alt+Bogus")]
    public void Invalid_hotkeys_give_null(string? text) =>
        Assert.Null(HotkeyParser.Parse(text));
}
