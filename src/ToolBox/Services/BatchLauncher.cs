using System.Diagnostics;
using System.IO;
using System.Text;

namespace ToolBox.Services;

internal static class BatchLauncher
{
    internal const string Switch = "--toolbox-run-batch";
    // cmd expands the two placeholders once. The replacement text's percent signs remain literal.
    // Keep delayed expansion disabled, including inside the user's batch file.
    internal const string Command = "/d /v:off /s /c \"\"%TOOLBOX_BATCH_FILE%\" %TOOLBOX_BATCH_ARGS%\"";

    internal static ProcessStartInfo StartInfo(string path, string arguments, string directory, bool hidden, bool elevate)
    {
        if (path.IndexOfAny(['"', '\r', '\n', '\0']) >= 0 || arguments.IndexOfAny(['\r', '\n', '\0']) >= 0)
            throw new ArgumentException("Bat-sökvägen eller argumenten innehåller ogiltiga tecken.");

        if (elevate)
        {
            // ShellExecute cannot supply a child environment. Ask Windows to elevate the installed
            // ToolBox app, passing its own argv without a shell. Only that process creates the cmd environment.
            var exe = Environment.ProcessPath ?? throw new InvalidOperationException();
            var helper = new ProcessStartInfo(exe) { UseShellExecute = true, Verb = "runas" };
            if (Path.GetFileName(exe).Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase))
                helper.ArgumentList.Add(typeof(App).Assembly.Location);
            helper.ArgumentList.Add(Switch);
            helper.ArgumentList.Add(path);
            helper.ArgumentList.Add(arguments);
            helper.ArgumentList.Add(directory.Length == 0 ? Environment.CurrentDirectory : Path.GetFullPath(directory));
            helper.ArgumentList.Add(hidden ? "hidden" : "normal");
            return helper;
        }

        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), Command)
        {
            UseShellExecute = false, CreateNoWindow = hidden, WorkingDirectory = directory,
        };
        start.Environment["TOOLBOX_BATCH_FILE"] = path;
        start.Environment["TOOLBOX_BATCH_ARGS"] = EscapeMetacharacters(arguments);
        // An empty value may be omitted from the environment, leaving its placeholder unexpanded.
        if (arguments.Length == 0) start.Arguments = "/d /v:off /s /c \"\"%TOOLBOX_BATCH_FILE%\"\"";
        return start;
    }

    internal static int Run(string[] args)
    {
        if (args.Length != 5 || args[0] != Switch || args[4] is not ("hidden" or "normal")) return 1;
        var extension = Path.GetExtension(args[1]);
        if (!extension.Equals(".bat", StringComparison.OrdinalIgnoreCase)
            && !extension.Equals(".cmd", StringComparison.OrdinalIgnoreCase)) return 1;
        try
        {
            var start = StartInfo(args[1], args[2], args[3], args[4] == "hidden", elevate: false);
            using var batch = Process.Start(start);
            if (batch is null) return 1;
            batch.WaitForExit();
            return batch.ExitCode;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException
                or ArgumentException or IOException or UnauthorizedAccessException) { return 1; }
    }

    internal static string EscapeMetacharacters(string arguments)
    {
        var result = new StringBuilder(arguments.Length);
        bool quoted = false;
        foreach (var c in arguments)
        {
            if (c == '"') quoted = !quoted;
            else if (!quoted && c is '&' or '|' or '<' or '>' or '(' or ')' or '^') result.Append('^');
            result.Append(c);
        }
        return result.ToString();
    }
}
