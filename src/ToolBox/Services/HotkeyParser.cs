using System.Windows.Input;
using ToolBox.Native;

namespace ToolBox.Services;

public static class HotkeyParser
{
    /// <summary>
    /// "Ctrl+Alt+T" -> (modifiers, virtual key). Null om texten inte går att tolka.
    /// Kräver Ctrl, Alt eller Win (Shift bara tillsammans med någon av dem) och exakt en huvudtangent.
    /// </summary>
    public static (uint Modifiers, uint Vk)? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        uint mods = 0;
        Key? key = null;
        foreach (var raw in text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            switch (raw.ToLowerInvariant())
            {
                case "ctrl" or "control": mods |= NativeMethods.MOD_CONTROL; break;
                case "alt": mods |= NativeMethods.MOD_ALT; break;
                case "shift": mods |= NativeMethods.MOD_SHIFT; break;
                case "win": mods |= NativeMethods.MOD_WIN; break;
                default:
                    if (key is not null) return null;   // bara en huvudtangent
                    var parsed = ParseKey(raw);
                    if (parsed is null) return null;
                    key = parsed;
                    break;
            }
        }

        const uint Required = NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT | NativeMethods.MOD_WIN;
        if (key is null || (mods & Required) == 0) return null;

        var vk = (uint)KeyInterop.VirtualKeyFromKey(key.Value);
        return vk == 0 ? null : (mods | NativeMethods.MOD_NOREPEAT, vk);
    }

    /// <summary>
    /// "1" blir D1. Andra tal avvisas, eftersom Enum.TryParse annars tar emot enumvärden
    /// ("6" skulle bli Key.Return).
    /// </summary>
    static Key? ParseKey(string raw)
    {
        if (raw.Length == 1 && raw[0] is >= '0' and <= '9') return Key.D0 + (raw[0] - '0');
        if (raw.Any(char.IsDigit) && raw.All(c => char.IsDigit(c) || c is '-' or '+')) return null;
        return Enum.TryParse<Key>(raw, true, out var k) && Enum.IsDefined(k) ? k : null;
    }
}
