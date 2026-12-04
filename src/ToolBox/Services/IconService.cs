using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ToolBox.Models;

namespace ToolBox.Services;

public static class IconService
{
    static readonly string[] ImageExt = { ".png", ".jpg", ".jpeg", ".bmp", ".ico", ".gif" };

    /// <summary>
    /// Icon = bildfil -> bild. Icon = emoji/text -> null (visas som text).
    /// Icon tom och Program -> programmets egen ikon.
    /// </summary>
    public static ImageSource? Resolve(ScriptEntry e)
    {
        try
        {
            var icon = Environment.ExpandEnvironmentVariables(e.Icon ?? "");
            if (icon.Length > 0)
            {
                if (ImageExt.Contains(Path.GetExtension(icon).ToLowerInvariant()) && File.Exists(icon))
                    return LoadFile(icon);
                return null;
            }
            if (e.Kind is ScriptKind.Program)
            {
                var exe = FindExecutable(Environment.ExpandEnvironmentVariables(e.Path));
                if (exe is not null) return FromExe(exe);
            }
        }
        catch { /* trasig ikon ska aldrig stoppa panelen */ }
        return null;
    }

    /// <summary>Fullständig sökväg, eller första träffen i PATH för t.ex. "taskmgr.exe".</summary>
    static string? FindExecutable(string name)
    {
        if (File.Exists(name)) return name;
        if (Path.IsPathRooted(name)) return null;
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var p = Path.Combine(dir.Trim(), name);
                if (File.Exists(p)) return p;
            }
            catch { }
        }
        return null;
    }

    static ImageSource LoadFile(string path)
    {
        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.DecodePixelWidth = 96;
        bmp.UriSource = new Uri(path);
        bmp.EndInit();
        bmp.Freeze();
        return bmp;
    }

    static ImageSource? FromExe(string exe)
    {
        using var icon = System.Drawing.Icon.ExtractAssociatedIcon(exe);
        if (icon is null) return null;
        var src = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty,
            BitmapSizeOptions.FromEmptyOptions());
        src.Freeze();
        return src;
    }
}
