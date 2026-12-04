using System.Windows.Media;

namespace ToolBox.Services;

/// <summary>Inbyggda linjeikoner (24x24). Ett script kan välja en med Icon = "film" och så vidare.</summary>
public static class IconCatalog
{
    static readonly Dictionary<string, Lazy<Geometry>> Geometries = new Dictionary<string, string>
    {
        ["terminal"] = "M4 17l6-6-6-6M12 19h8",
        ["folder"] = "M4 20h16a2 2 0 0 0 2-2V8a2 2 0 0 0-2-2h-7.93a2 2 0 0 1-1.66-.9l-.82-1.2A2 2 0 0 0 7.93 3H4a2 2 0 0 0-2 2v13c0 1.1.9 2 2 2Z",
        ["chart"] = "M3 3v18h18M7 16v-5M12 16V7M17 16v-3",
        ["monitor"] = "M3 4h18a1 1 0 0 1 1 1v10a1 1 0 0 1-1 1H3a1 1 0 0 1-1-1V5a1 1 0 0 1 1-1zM8 20h8M12 16v4",
        ["link"] = "M10 13a5 5 0 0 0 7.54.54l3-3a5 5 0 0 0-7.07-7.07l-1.72 1.71M14 11a5 5 0 0 0-7.54-.54l-3 3a5 5 0 0 0 7.07 7.07l1.71-1.71",
        ["zap"] = "M13 2L3 14h9l-1 8 10-12h-9l1-8z",
        ["code"] = "M16 18l6-6-6-6M8 6l-6 6 6 6",
        ["file"] = "M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8zM14 2v6h6",
        ["play"] = "M5 3l14 9-14 9V3z",
        ["cloud"] = "M18 10h-1.26A8 8 0 1 0 9 20h9a5 5 0 0 0 0-10z",
        ["database"] = "M12 8c4.97 0 9-1.34 9-3s-4.03-3-9-3-9 1.34-9 3 4.03 3 9 3zM3 5v14c0 1.66 4.03 3 9 3s9-1.34 9-3V5M3 12c0 1.66 4.03 3 9 3s9-1.34 9-3",
        ["settings"] = "M4 21v-7M4 10V3M12 21v-9M12 8V3M20 21v-5M20 12V3M1 14h6M9 8h6M17 16h6",
        ["scissors"] = "M6 9a3 3 0 1 0 0-6 3 3 0 0 0 0 6zM6 21a3 3 0 1 0 0-6 3 3 0 0 0 0 6zM20 4L8.12 15.88M14.47 14.48L20 20M8.12 8.12L12 12",
        ["film"] = "M2 4h20v16H2zM7 4v16M17 4v16M2 12h20M2 8h5M2 16h5M17 8h5M17 16h5",
        ["camera"] = "M23 19a2 2 0 0 1-2 2H3a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h4l2-3h6l2 3h4a2 2 0 0 1 2 2zM12 17a4 4 0 1 0 0-8 4 4 0 0 0 0 8z",
        ["music"] = "M9 18V5l12-2v13M6 21a3 3 0 1 0 0-6 3 3 0 0 0 0 6zM18 19a3 3 0 1 0 0-6 3 3 0 0 0 0 6z",
        ["image"] = "M3 3h18v18H3zM8.5 10a1.5 1.5 0 1 0 0-3 1.5 1.5 0 0 0 0 3zM21 15l-5-5L5 21",
        ["download"] = "M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4M7 10l5 5 5-5M12 15V3",
        ["trash"] = "M3 6h18M8 6V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2M19 6l-1 14a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2L5 6",
        ["search"] = "M11 19a8 8 0 1 0 0-16 8 8 0 0 0 0 16zM21 21l-4.3-4.3",
        ["star"] = "M12 2l3.1 6.3 6.9 1-5 4.9 1.2 6.8L12 17.8 5.8 21l1.2-6.8-5-4.9 6.9-1z",
    }.ToDictionary(
        pair => pair.Key, pair => new Lazy<Geometry>(() =>
        {
            var geometry = Geometry.Parse(pair.Value);
            geometry.Freeze();
            return geometry;
        }), StringComparer.OrdinalIgnoreCase);

    public static Geometry? GetGeometry(string name)
    {
        return Geometries.TryGetValue(name.Trim(), out var cached) ? cached.Value : null;
    }

    /// <summary>Standardikon när scriptet inte valt någon.</summary>
    public static string DefaultFor(Models.ScriptKind kind) => kind switch
    {
        Models.ScriptKind.PowerShell => "zap",
        Models.ScriptKind.Python => "code",
        Models.ScriptKind.Batch => "terminal",
        Models.ScriptKind.Folder => "folder",
        Models.ScriptKind.Url => "link",
        _ => "terminal",
    };
}
