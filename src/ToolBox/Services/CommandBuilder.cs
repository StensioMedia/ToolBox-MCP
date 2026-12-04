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
            ScriptKind.Url => TryWebAddress(path, out var address)
                ? new(address!.AbsoluteUri, "", "", false, false)
                : throw new ArgumentException(WebAddressError, nameof(e)),
            _ => new(path, args, workDir, hidden, e.RunAsAdmin),
        };
    }

    /// <summary>Tar bort mellanslag och citattecken runt sökvägen, t.ex. från "Kopiera som sökväg".</summary>
    static string Unquote(string? path) => (path ?? "").Trim().Trim('"');

    static string Quote(string s) => "\"" + s + "\"";

    internal const string WebAddressError = "Ange en webbadress med http, https eller mailto.";

    internal static bool TryWebAddress(string input, out Uri? address, bool allowBareHost = false)
    {
        var text = input.Trim();
        if (allowBareHost && text.Length > 0 && !text.StartsWith('/') && !text.Contains('\\'))
        {
            var host = text.Split('/', '?', '#')[0];
            // Preserve the editor's shortcut for bare domains, including an optional numeric port.
            var colon = host.LastIndexOf(':');
            if (colon > 0 && ushort.TryParse(host[(colon + 1)..], out _)) host = host[..colon];
            if ((host.Contains('.') || host.Equals("localhost", StringComparison.OrdinalIgnoreCase))
                && Uri.CheckHostName(host) is UriHostNameType.Dns or UriHostNameType.IPv4)
                text = "https://" + text;
        }

        return Uri.TryCreate(text, UriKind.Absolute, out address)
            && (address.Scheme == Uri.UriSchemeMailto
                || ((address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps)
                    && address.Host.Length > 0));
    }

    /// <summary>Gissar typ från filändelse, används vid drag och släpp.</summary>
    public static ScriptKind GuessKind(string path)
    {
        path = Unquote(path);
        if (Directory.Exists(path)) return ScriptKind.Folder;
        if (TryWebAddress(path, out _)) return ScriptKind.Url;
        return Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".ps1" => ScriptKind.PowerShell,
            ".py" or ".pyw" => ScriptKind.Python,
            ".bat" or ".cmd" => ScriptKind.Batch,
            _ => ScriptKind.Program,
        };
    }
}
