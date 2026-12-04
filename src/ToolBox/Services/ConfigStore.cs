using System.IO;
using System.Text.Json;
using ToolBox.Models;

namespace ToolBox.Services;

public static class ConfigStore
{
    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ToolBox", "scripts.json");

    internal static string CategoryForNewEntry(IEnumerable<ScriptEntry> entries, string preferred)
    {
        // Keep a catalog's existing default group when the display language changes.
        var english = UiText.Resources.GetString("General", System.Globalization.CultureInfo.InvariantCulture);
        var swedish = UiText.Resources.GetString("General", System.Globalization.CultureInfo.GetCultureInfo("sv"));
        string? existing = null;
        foreach (var entry in entries)
        {
            if (string.Equals(entry.Category, preferred, StringComparison.OrdinalIgnoreCase)) return entry.Category;
            if (string.Equals(entry.Category, english, StringComparison.OrdinalIgnoreCase)
                || string.Equals(entry.Category, swedish, StringComparison.OrdinalIgnoreCase)) existing ??= entry.Category;
        }
        return existing ?? preferred;
    }

    public static LoadResult Load(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                var dir = Path.GetDirectoryName(Path.GetFullPath(path))!;
                var sample = CreateSample(dir);
                WriteSampleScript(dir);
                Save(path, sample);
                return new(sample, null);
            }
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(fs);
            return ConfigFormat.Parse(reader.ReadToEnd());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new(new ToolBoxConfig(), UiText.Format("ReadError", e.Message));
        }
    }

    /// <summary>
    /// Skriver atomiskt via en unik temporär fil och sparar föregående version som .bak.
    /// Kastar om filen fortfarande är låst efter några försök, så att anroparen kan visa felet.
    /// </summary>
    public static void Save(string path, ToolBoxConfig config)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(tmp, JsonSerializer.Serialize(config, ConfigFormat.Json));
            Retry(() =>
            {
                if (File.Exists(path)) File.Copy(path, path + ".bak", overwrite: true);
                File.Move(tmp, path, overwrite: true);
            });
        }
        finally
        {
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch { /* bara städning */ }
        }
    }

    const int Attempts = 4;
    static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(50);

    static void Retry(Action action)
    {
        for (var attempt = 1; ; attempt++)
        {
            try { action(); return; }
            catch (Exception e) when (attempt < Attempts && e is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(RetryDelay);
            }
        }
    }

    /// <summary>Exempellistan. Exempelscriptet ligger i undermappen scripts bredvid scripts.json.</summary>
    public static ToolBoxConfig CreateSample(string configDir) => new()
    {
        Scripts =
        {
            new() { Name = UiText.Get("Terminal"), Icon = "terminal", Category = UiText.Get("System"), Kind = ScriptKind.Program, Path = "wt.exe", Favorite = true },
            new() { Name = UiText.Get("Explorer"), Icon = "folder", Category = UiText.Get("System"), Kind = ScriptKind.Folder, Path = "%USERPROFILE%", Favorite = true },
            new() { Name = UiText.Get("TaskManager"), Icon = "chart", Category = UiText.Get("System"), Kind = ScriptKind.Program, Path = "taskmgr.exe" },
            new() { Name = UiText.Get("Desktop"), Icon = "monitor", Category = UiText.Get("System"), Kind = ScriptKind.Folder, Path = "%USERPROFILE%\\Desktop" },
            new() { Name = "GitHub", Icon = "link", Category = UiText.Get("Links"), Kind = ScriptKind.Url, Path = "https://github.com/StensioMedia/ToolBox-MCP" },
            new() { Name = "Hello (PowerShell)", Icon = "zap", Category = UiText.Get("Examples"), Kind = ScriptKind.PowerShell, Path = SampleScriptPath(configDir) },
        },
    };

    static string SampleScriptPath(string configDir) => Path.Combine(configDir, "scripts", "hello.ps1");

    static void WriteSampleScript(string configDir)
    {
        var file = SampleScriptPath(configDir);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        if (!File.Exists(file))
            File.WriteAllText(file, $"Write-Host '{UiText.Get("HelloScript")}'\nStart-Sleep -Seconds 2\n");
    }
}
