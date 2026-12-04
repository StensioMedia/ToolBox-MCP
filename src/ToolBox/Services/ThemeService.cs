using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using ToolBox.Models;

namespace ToolBox.Services;

/// <summary>Panelens färger. Utseendet är fast mörkt, bara accentfärg och genomskinlighet går att ändra.</summary>
public static class ThemeService
{
    public static readonly Color DefaultAccent = Color.FromRgb(0x6C, 0x9B, 0xFF);

    public static void Apply(Settings s)
    {
        var accent = ResolveAccent(s.Accent);
        var res = Application.Current.Resources;

        Set(res, "PanelTint", Color.FromRgb(0x14, 0x14, 0x1A));
        Set(res, "PanelStroke", Color.FromArgb(0x1F, 255, 255, 255));
        Set(res, "TextBrush", Colors.White);
        Set(res, "SubTextBrush", Color.FromArgb(0xB0, 255, 255, 255));
        Set(res, "TileBrush", Color.FromArgb(0x17, 255, 255, 255));
        Set(res, "SelBrush", Color.FromArgb(0x4D, accent.R, accent.G, accent.B));
        Set(res, "SelRing", Color.FromArgb(0x80, Lift(accent).R, Lift(accent).G, Lift(accent).B));
        Set(res, "AccentBrush", accent);
        Set(res, "AccentSoft", Lift(accent));
        Set(res, "OkBrush", Color.FromRgb(0x5F, 0xD9, 0xA0));
        Set(res, "ErrBrush", Color.FromRgb(0xF7, 0x76, 0x8E));
        Set(res, "FooterBrush", Color.FromArgb(0x38, 0, 0, 0));
        Set(res, "DividerBrush", Color.FromArgb(0x17, 255, 255, 255));
        Set(res, "ChipBrush", Color.FromArgb(0x29, 255, 255, 255));
        Set(res, "ChipStroke", Color.FromArgb(0x2E, 255, 255, 255));
        Set(res, "TabCheckedBg", accent);
        Set(res, "TabCheckedFg", Color.FromRgb(0x0B, 0x1B, 0x33));
        Set(res, "CardBrush", Color.FromArgb(0x17, 255, 255, 255));
        Set(res, "CardHoverBrush", Color.FromArgb(0x29, 255, 255, 255));
        Set(res, "CardPressBrush", Color.FromArgb(0x3A, 255, 255, 255));
    }

    /// <summary>Skalfaktor mot designens grundstorlek (110 procent). Okända värden blir 100 procent.</summary>
    public static double ScaleFactor(int percent) => (percent is 90 or 100 or 110 ? percent : 100) / 110.0;

    public static bool TryParseColor(string? hex, out Color color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(hex) || !hex.StartsWith('#')) return false;
        try { color = (Color)ColorConverter.ConvertFromString(hex); return true; }
        catch (FormatException) { return false; }
    }

    /// <summary>Windows egen accentfärg, oberoende av vald färg.</summary>
    public static Color SystemAccent() => ReadAccent();

    static Color ResolveAccent(string? setting)
    {
        if (string.IsNullOrEmpty(setting)) return DefaultAccent;
        if (setting.Equals("windows", StringComparison.OrdinalIgnoreCase)) return Readable(ReadAccent());
        return TryParseColor(setting, out var c) ? Color.FromRgb(c.R, c.G, c.B) : DefaultAccent;
    }

    /// <summary>Ljusare variant av accenten, för text och ringar på mörk bakgrund.</summary>
    static Color Lift(Color c)
    {
        byte Mix(byte v) => (byte)(v + (255 - v) * 0.35);
        return Color.FromRgb(Mix(c.R), Mix(c.G), Mix(c.B));
    }

    static void Set(ResourceDictionary res, string key, Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        res[key] = b;
    }

    static Color ReadAccent()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM");
            if (k?.GetValue("AccentColor") is int abgr)
                return Color.FromRgb((byte)(abgr & 0xFF), (byte)((abgr >> 8) & 0xFF), (byte)((abgr >> 16) & 0xFF));
        }
        catch { }
        return Color.FromRgb(0x00, 0x78, 0xD4);
    }

    /// <summary>Mörka accentfärger blir osynliga på mörk bakgrund, så de ljusas upp.</summary>
    static Color Readable(Color c)
    {
        var lum = (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255;
        if (lum >= 0.45) return c;
        var t = (0.45 - lum) * 1.6;
        byte Mix(byte v) => (byte)(v + (255 - v) * t);
        return Color.FromRgb(Mix(c.R), Mix(c.G), Mix(c.B));
    }
}
