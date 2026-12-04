using ToolBox.Models;
using ToolBox.Services;

namespace ToolBox.Tests;

public class CommandBuilderTests
{
    static ScriptEntry Entry(ScriptKind kind, string path, string args = "") =>
        new() { Name = "x", Kind = kind, Path = path, Arguments = args };

    [Fact]
    public void PowerShell_uses_file_with_bypass()
    {
        var s = CommandBuilder.Build(Entry(ScriptKind.PowerShell, @"C:\a b\t.ps1", "-Foo 1"));
        Assert.Equal("powershell.exe", s.FileName);
        Assert.Equal("-NoProfile -ExecutionPolicy Bypass -File \"C:\\a b\\t.ps1\" -Foo 1", s.Arguments);
    }

    [Fact]
    public void Python_hidden_uses_pythonw()
    {
        var e = Entry(ScriptKind.Python, @"C:\t.py");
        e.Window = WindowMode.Hidden;
        var s = CommandBuilder.Build(e);
        Assert.Equal("pythonw.exe", s.FileName);
        Assert.True(s.Hidden);
    }

    [Fact]
    public void Python_visible_uses_python()
    {
        Assert.Equal("python.exe", CommandBuilder.Build(Entry(ScriptKind.Python, @"C:\t.py")).FileName);
    }

    [Fact]
    public void Batch_runs_through_cmd()
    {
        var s = CommandBuilder.Build(Entry(ScriptKind.Batch, @"C:\t.bat", "hej"));
        Assert.Equal("cmd.exe", s.FileName);
        Assert.Equal("hej", s.StartInfo().Environment["TOOLBOX_BATCH_ARGS"]);
    }

    [Fact]
    public void Folder_opens_in_explorer()
    {
        var s = CommandBuilder.Build(Entry(ScriptKind.Folder, @"C:\Temp"));
        Assert.Equal("explorer.exe", s.FileName);
        Assert.Equal("\"C:\\Temp\"", s.Arguments);
    }

    [Fact]
    public void Url_is_passed_through()
    {
        Assert.Equal("https://x.se", CommandBuilder.Build(Entry(ScriptKind.Url, "https://x.se")).FileName);
    }

    [Fact]
    public void Environment_variables_are_expanded()
    {
        Environment.SetEnvironmentVariable("TOOLBOX_TEST_DIR", @"C:\tbx test");
        try
        {
            var s = CommandBuilder.Build(Entry(ScriptKind.Program, @"%TOOLBOX_TEST_DIR%\x.exe"));
            Assert.Equal(@"C:\tbx test\x.exe", s.FileName);
        }
        finally { Environment.SetEnvironmentVariable("TOOLBOX_TEST_DIR", null); }
    }

    [Theory]
    [InlineData(ScriptKind.Program, "\"C:\\Program Files\\x.exe\"")]
    [InlineData(ScriptKind.Program, "  \"C:\\Program Files\\x.exe\"  ")]
    public void Surrounding_quotes_are_removed_from_program_paths(ScriptKind kind, string path) =>
        Assert.Equal(@"C:\Program Files\x.exe", CommandBuilder.Build(Entry(kind, path)).FileName);

    [Theory]
    [InlineData(ScriptKind.PowerShell, "-NoProfile -ExecutionPolicy Bypass -File \"C:\\a b\\t\"")]
    [InlineData(ScriptKind.Python, "\"C:\\a b\\t\"")]
    [InlineData(ScriptKind.Folder, "\"C:\\a b\\t\"")]
    public void Already_quoted_paths_are_quoted_exactly_once(ScriptKind kind, string expected) =>
        Assert.Equal(expected, CommandBuilder.Build(Entry(kind, "\"C:\\a b\\t\"")).Arguments);

    [Theory]
    [InlineData(ScriptKind.Batch, "\"C:\\a\" & calc & \"b\"")]
    [InlineData(ScriptKind.PowerShell, "C:\\a\"b.ps1")]
    [InlineData(ScriptKind.PowerShell, "\"")]
    [InlineData(ScriptKind.Program, "\"\"")]
    public void Paths_with_inner_quotes_or_nothing_left_are_rejected(ScriptKind kind, string path) =>
        Assert.Throws<ArgumentException>(() => CommandBuilder.Build(Entry(kind, path)));

    [Theory]
    [InlineData("a & b", "a ^& b")]
    [InlineData("a|b", "a^|b")]
    [InlineData("<in >out", "^<in ^>out")]
    [InlineData("(x)", "^(x^)")]
    [InlineData("a^b", "a^^b")]
    [InlineData("%USERNAME%", "%USERNAME%")]
    [InlineData("100%", "100%")]
    [InlineData("\"a & b\" & c", "\"a & b\" ^& c")]
    public void Batch_arguments_are_escaped_for_cmd(string args, string escaped)
    {
        var s = CommandBuilder.Build(Entry(ScriptKind.Batch, @"C:\t.bat", args));
        Assert.Equal(escaped, s.StartInfo().Environment["TOOLBOX_BATCH_ARGS"]);
    }

    [Theory]
    [InlineData("a & echo INJECTED")]
    [InlineData("https://x.se/?a=1&b=2")]
    [InlineData("%USERNAME%")]
    [InlineData("a|b")]
    [InlineData("100%")]
    [InlineData("")]
    [InlineData("(x) <y> ^z")]
    // Citerade argument lämnas orörda och fungerar i cmd, men den här bat-filens set "ALL=%*" klarar inte
    // citattecken i %*, så de prövas bara i Batch_arguments_are_escaped_for_cmd.
    public void Batch_receives_arguments_verbatim_when_run_through_cmd(string args)
    {
        var dir = Path.Combine(Path.GetTempPath(), "toolbox R&D " + Guid.NewGuid());
        Directory.CreateDirectory(dir);
        try
        {
            var bat = Path.Combine(dir, "echo args.bat");
            File.WriteAllText(bat, "@setlocal enabledelayedexpansion\r\n@set \"ALL=%*\"\r\n@(echo(!ALL!)>\"%~dp0out.txt\"\r\n");
            var spec = CommandBuilder.Build(Entry(ScriptKind.Batch, bat, args));

            var psi = spec.StartInfo();
            psi.CreateNoWindow = true;
            psi.WorkingDirectory = dir;
            using (var p = System.Diagnostics.Process.Start(psi)!)
                Assert.True(p.WaitForExit(10_000), "cmd.exe blev inte klar");

            var outFile = Path.Combine(dir, "out.txt");
            Assert.True(File.Exists(outFile), "bat-filen skrev ingen out.txt");
            Assert.Equal(args, File.ReadAllText(outFile).TrimEnd('\r', '\n'));
            Assert.Equal(new[] { "echo args.bat", "out.txt" }, Directory.GetFiles(dir).Select(Path.GetFileName).Order());
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Batch_receives_a_quoted_percent_expression_literally()
    {
        var dir = Directory.CreateTempSubdirectory("toolbox-args-");
        try
        {
            var batch = Path.Combine(dir.FullName, "record.cmd");
            File.WriteAllText(batch, "@setlocal DisableDelayedExpansion\r\n@set \"VALUE=%~1\"\r\n@setlocal EnableDelayedExpansion\r\n@echo(!VALUE!>out.txt\r\n");
            var spec = CommandBuilder.Build(Entry(ScriptKind.Batch, batch, "\"%TOOLBOX_LITERAL_TEST%\""));
            var start = spec.StartInfo();
            start.CreateNoWindow = true;
            start.WorkingDirectory = dir.FullName;
            start.Environment["TOOLBOX_LITERAL_TEST"] = "expanded";
            using var process = System.Diagnostics.Process.Start(start)!;
            Assert.True(process.WaitForExit(10000));
            Assert.Equal("%TOOLBOX_LITERAL_TEST%", File.ReadAllText(Path.Combine(dir.FullName, "out.txt")).TrimEnd('\r', '\n'));
        }
        finally { dir.Delete(true); }
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Elevated_batch_uses_the_same_literal_argument_path(bool configured, bool force)
    {
        var dir = Directory.CreateTempSubdirectory("toolbox-admin-args-");
        try
        {
            var batch = Path.Combine(dir.FullName, "record.cmd");
            File.WriteAllText(batch, "@setlocal DisableDelayedExpansion\r\n@set \"VALUE=%~1\"\r\n@setlocal EnableDelayedExpansion\r\n@echo(!VALUE!>out.txt\r\n@exit /b 17\r\n");
            var entry = Entry(ScriptKind.Batch, batch, "\"%USERNAME%\"");
            entry.WorkingDirectory = dir.FullName;
            entry.RunAsAdmin = configured;
            entry.Window = WindowMode.Hidden;
            var helper = CommandBuilder.Build(entry).StartInfo(force);
            Assert.True(helper.UseShellExecute);
            Assert.Equal("runas", helper.Verb);
            // Exercise the post-consent entry point without showing a UAC prompt in CI.
            var hosted = Path.GetFileName(helper.FileName).Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase);
            if (hosted) Assert.Equal(typeof(App).Assembly.Location, helper.ArgumentList[0]);
            var arguments = helper.ArgumentList.Skip(hosted ? 1 : 0).ToArray();
            Assert.Equal(BatchLauncher.Switch, arguments[0]);
            Assert.Equal(17, BatchLauncher.Run(arguments));
            Assert.Equal("%USERNAME%", File.ReadAllText(Path.Combine(dir.FullName, "out.txt")).Trim());
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public void Elevated_entry_point_rejects_non_batch_targets() =>
        Assert.Equal(1, BatchLauncher.Run([BatchLauncher.Switch, "example.exe", "", "", "normal"]));

    [Fact]
    public void Admin_flag_is_carried()
    {
        var e = Entry(ScriptKind.Program, "cmd.exe");
        e.RunAsAdmin = true;
        Assert.True(CommandBuilder.Build(e).Admin);
    }

    [Theory]
    [InlineData(@"C:\a.ps1", ScriptKind.PowerShell)]
    [InlineData(@"C:\a.py", ScriptKind.Python)]
    [InlineData(@"C:\a.bat", ScriptKind.Batch)]
    [InlineData(@"C:\a.exe", ScriptKind.Program)]
    [InlineData("https://x.se", ScriptKind.Url)]
    [InlineData(@"C:\A.PS1", ScriptKind.PowerShell)]
    [InlineData(@"C:\a.pyw", ScriptKind.Python)]
    [InlineData(@"C:\a.cmd", ScriptKind.Batch)]
    [InlineData("\"C:\\x\\a.ps1\"", ScriptKind.PowerShell)]
    [InlineData("  C:\\x\\a.ps1  ", ScriptKind.PowerShell)]
    [InlineData("\"https://x.se\"", ScriptKind.Url)]
    public void GuessKind_from_path(string path, ScriptKind expected) =>
        Assert.Equal(expected, CommandBuilder.GuessKind(path));
}
