namespace ToolBox.Models;

public enum ScriptKind
{
    PowerShell,
    Python,
    Batch,
    Program,
    Folder,
    Url,
}

public enum WindowMode
{
    Visible,
    Hidden,
}

public sealed class ScriptEntry
{
    public string Name { get; set; } = "";
    public string Icon { get; set; } = "";
    public string Category { get; set; } = "Allmänt";
    public ScriptKind Kind { get; set; } = ScriptKind.Program;
    public string Path { get; set; } = "";
    public string Arguments { get; set; } = "";
    public string WorkingDirectory { get; set; } = "";
    public WindowMode Window { get; set; } = WindowMode.Visible;
    public bool RunAsAdmin { get; set; }
    public bool Favorite { get; set; }
}

public sealed class Settings
{
    public string Hotkey { get; set; } = "Ctrl+Alt+T";
    /// <summary>Visar knappen längst ner till vänster vid aktivitetsfältet.</summary>
    public bool ShowButton { get; set; } = true;
    public string Language { get; set; } = "auto";
    public bool EmbedButton { get; set; } = true;
    /// <summary>Knappens läge i pixlar från primära skärmens övre vänstra hörn. -1 = standardplatsen vid aktivitetsfältet.</summary>
    public int ButtonX { get; set; } = -1;
    public int ButtonY { get; set; } = -1;
    /// <summary>Knappens läge i aktivitetsfältet efter Ctrl+dra: avstånd i pixlar från fältets högra kant. -1 = standardplatsen.</summary>
    public int ButtonOffsetRight { get; set; } = -1;
    public bool Autostart { get; set; }

    /// <summary>Döljer rullisten i listan. Panelen blir i stället så hög att alla script får plats.</summary>
    public bool HideScrollbar { get; set; }

    /// <summary>Tom = standardfärgen, "windows" = Windows accent, annars #RRGGBB.</summary>
    public string Accent { get; set; } = "";
    /// <summary>Storlek: 90, 100 eller 110 procent.</summary>
    public int Scale { get; set; } = 100;
    /// <summary>Panelens bredd i pixlar.</summary>
    public int PanelWidth { get; set; } = 480;
    /// <summary>Off, Fast, Normal eller Slow.</summary>
    public string Animation { get; set; } = "Normal";
}

public sealed class ToolBoxConfig
{
    public Settings Settings { get; set; } = new();
    public List<ScriptEntry> Scripts { get; set; } = new();
}
