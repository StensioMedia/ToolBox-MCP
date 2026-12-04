using System.Diagnostics;
using System.IO;
using ToolBox.Models;

namespace ToolBox.Services;

public sealed record LaunchSpec(
    string FileName,
    string Arguments,
    string WorkingDirectory,
    bool Hidden,
    bool Admin)
{
    internal string? BatchPath { get; init; }
    internal string? BatchArguments { get; init; }

    internal ProcessStartInfo StartInfo(bool forceAdmin = false)
    {
        if (BatchPath is { } path)
            return BatchLauncher.StartInfo(path, BatchArguments!, WorkingDirectory, Hidden, Admin || forceAdmin);
        var start = new ProcessStartInfo(FileName, Arguments)
        {
            UseShellExecute = true,
            WindowStyle = Hidden ? ProcessWindowStyle.Hidden : ProcessWindowStyle.Normal,
            WorkingDirectory = WorkingDirectory,
        };
        if (Admin || forceAdmin) start.Verb = "runas";
        return start;
    }
}

/// <summary>Gör om en ScriptEntry till ett kommando. Ren logik, inga processer startas här.</summary>
public static class CommandBuilder
{
    /// <exception cref="ArgumentException">Sökvägen är tom eller innehåller citattecken inuti.</exception>
    public static LaunchSpec Build(ScriptEntry e)
    {
        var raw = Unquote(e.Path);
        if (raw.Length == 0) throw new ArgumentException("Sökvägen är tom.", nameof(e));
        if (raw.Contains('"')) throw new ArgumentException($"Sökvägen innehåller citattecken: {e.Path}", nameof(e));

        var path = Environment.ExpandEnvironmentVariables(raw);
        var workDir = string.IsNullOrWhiteSpace(e.WorkingDirectory)
            ? ""
            : Environment.ExpandEnvironmentVariables(e.WorkingDirectory.Trim());
        var hidden = e.Window == WindowMode.Hidden;
        var args = (e.Arguments ?? "").Trim();
        var extra = args.Length == 0 ? "" : " " + args;

        return e.Kind switch
        {
            ScriptKind.PowerShell => new(
                "powershell.exe",
                $"-NoProfile -ExecutionPolicy Bypass -File {Quote(path)}{extra}",
                workDir, hidden, e.RunAsAdmin),
            ScriptKind.Python => new(
                hidden ? "pythonw.exe" : "python.exe",
                $"{Quote(path)}{extra}",
                workDir, hidden, e.RunAsAdmin),
            ScriptKind.Batch => new LaunchSpec("cmd.exe", BatchLauncher.Command, workDir, hidden, e.RunAsAdmin)
            {
                BatchPath = path, BatchArguments = args,
            },
            ScriptKind.Folder => new("explorer.exe", Quote(path), "", false, false),
            ScriptKind.Url => new(path, "", "", false, false),
            _ => new(path, args, workDir, hidden, e.RunAsAdmin),
        };
    }

    /// <summary>Tar bort mellanslag och citattecken runt sökvägen, t.ex. från "Kopiera som sökväg".</summary>
    static string Unquote(string? path) => (path ?? "").Trim().Trim('"');

    static string Quote(string s) => "\"" + s + "\"";

    /// <summary>Gissar typ från filändelse, används vid drag och släpp.</summary>
    public static ScriptKind GuessKind(string path)
    {
        path = Unquote(path);
        if (Directory.Exists(path)) return ScriptKind.Folder;
        if (path.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return ScriptKind.Url;
        return Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".ps1" => ScriptKind.PowerShell,
            ".py" or ".pyw" => ScriptKind.Python,
            ".bat" or ".cmd" => ScriptKind.Batch,
            _ => ScriptKind.Program,
        };
    }
}
