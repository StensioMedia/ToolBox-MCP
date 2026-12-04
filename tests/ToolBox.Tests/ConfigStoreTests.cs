using ToolBox.Models;
using ToolBox.Services;

namespace ToolBox.Tests;

public class ConfigStoreTests
{
    [Fact]
    public void Parses_valid_json_with_string_enums()
    {
        var r = ConfigFormat.Parse("""
            { "scripts": [ { "name": "A", "kind": "Python", "path": "a.py", "window": "Hidden" } ] }
            """);
        Assert.Null(r.Error);
        var s = Assert.Single(r.Config.Scripts);
        Assert.Equal(ScriptKind.Python, s.Kind);
        Assert.Equal(WindowMode.Hidden, s.Window);
        Assert.Equal("Allmänt", s.Category);
    }

    [Fact]
    public void Broken_json_returns_error()
    {
        var r = ConfigFormat.Parse("{ nope");
        Assert.NotNull(r.Error);
        Assert.Empty(r.Config.Scripts);
    }

    [Fact]
    public void Entry_without_path_is_rejected()
    {
        var r = ConfigFormat.Parse("""{ "scripts": [ { "name": "A" } ] }""");
        Assert.Contains("'A'", r.Error);
    }

    [Fact]
    public void Allows_comments_and_trailing_commas()
    {
        var r = ConfigFormat.Parse("""
            { // kommentar
              "scripts": [ { "name": "A", "path": "a.exe", }, ] }
            """);
        Assert.Null(r.Error);
    }

    [Fact]
    public void Save_then_load_roundtrips()
    {
        var path = Path.Combine(Path.GetTempPath(), "toolbox-test-" + Guid.NewGuid() + ".json");
        try
        {
            var cfg = new ToolBoxConfig();
            cfg.Scripts.Add(new() { Name = "A", Path = "a.exe", Favorite = true });
            ConfigStore.Save(path, cfg);
            var r = ConfigStore.Load(path);
            Assert.Null(r.Error);
            Assert.True(Assert.Single(r.Config.Scripts).Favorite);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Null_script_elements_are_dropped_without_error()
    {
        var r = ConfigFormat.Parse("""{ "scripts": [ null ] }""");
        Assert.Null(r.Error);
        Assert.Empty(r.Config.Scripts);
    }

    [Fact]
    public void Null_hotkey_becomes_the_default()
    {
        var r = ConfigFormat.Parse("""{ "settings": { "hotkey": null }, "scripts": [] }""");
        Assert.Null(r.Error);
        Assert.Equal("Ctrl+Alt+T", r.Config.Settings.Hotkey);
    }

    [Fact]
    public void Empty_hotkey_becomes_the_default() =>
        Assert.Equal("Ctrl+Alt+T", ConfigFormat.Parse("""{ "settings": { "hotkey": " " } }""").Config.Settings.Hotkey);

    [Fact]
    public void Null_accent_and_animation_get_their_defaults()
    {
        var s = ConfigFormat.Parse("""{ "settings": { "accent": null, "animation": null } }""").Config.Settings;
        Assert.Equal("", s.Accent);
        Assert.Equal("Normal", s.Animation);
    }

    [Fact]
    public void Null_text_fields_on_a_script_become_empty()
    {
        var r = ConfigFormat.Parse("""
            { "scripts": [ { "name": "A", "path": "a.exe", "arguments": null, "workingDirectory": null, "icon": null, "category": null } ] }
            """);
        Assert.Null(r.Error);
        var s = Assert.Single(r.Config.Scripts);
        Assert.Equal("", s.Arguments);
        Assert.Equal("", s.WorkingDirectory);
        Assert.Equal("", s.Icon);
        Assert.Equal("Allmänt", s.Category);
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("""{ "scripts": {} }""")]
    [InlineData("""{ "scripts": [ 1 ] }""")]
    [InlineData("""{ "settings": null, "scripts": null }""")]
    public void Parse_never_throws(string text)
    {
        var r = ConfigFormat.Parse(text);
        Assert.NotNull(r.Config);
    }

    static string NewTempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "toolbox-test-" + Guid.NewGuid());
        Directory.CreateDirectory(dir);
        return dir;
    }

    [Fact]
    public void Load_of_missing_file_writes_only_inside_its_own_folder()
    {
        var dir = NewTempDir();
        try
        {
            var path = Path.Combine(dir, "scripts.json");
            var r = ConfigStore.Load(path);
            Assert.Null(r.Error);
            Assert.True(File.Exists(path));
            var hello = Path.Combine(dir, "scripts", "hello.ps1");
            Assert.True(File.Exists(hello));
            Assert.Contains(r.Config.Scripts, s => s.Kind == ScriptKind.PowerShell && s.Path == hello);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Load_returns_an_error_instead_of_throwing_when_the_path_is_unusable()
    {
        var dir = NewTempDir();
        try
        {
            var path = Path.Combine(dir, "scripts.json");
            Directory.CreateDirectory(path);   // en mapp där filen borde ligga
            var r = ConfigStore.Load(path);
            Assert.NotNull(r.Error);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Save_keeps_the_previous_file_as_bak()
    {
        var dir = NewTempDir();
        try
        {
            var path = Path.Combine(dir, "scripts.json");
            File.WriteAllText(path, "gammalt innehåll");
            File.WriteAllText(path + ".bak", "ännu äldre");
            ConfigStore.Save(path, new ToolBoxConfig());
            Assert.Equal("gammalt innehåll", File.ReadAllText(path + ".bak"));
            Assert.Null(ConfigStore.Load(path).Error);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Save_does_not_collide_with_a_locked_fixed_tmp_file()
    {
        var dir = NewTempDir();
        try
        {
            var path = Path.Combine(dir, "scripts.json");
            using (new FileStream(path + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None))
                ConfigStore.Save(path, new ToolBoxConfig());
            Assert.Null(ConfigStore.Load(path).Error);
            Assert.DoesNotContain(Directory.GetFiles(dir, "*.tmp"), f => !f.EndsWith("scripts.json.tmp"));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Save_retries_while_a_reader_briefly_holds_the_file()
    {
        var dir = NewTempDir();
        var path = Path.Combine(dir, "scripts.json");
        File.WriteAllText(path, "{}");
        // Som Load före rättelsen: delar läs/skriv men inte radering, så att flytten över filen nekas.
        using var locked = new ManualResetEventSlim();
        using var saving = new ManualResetEventSlim();
        // xUnit can occupy its scheduler while Save is blocked. Release the real Windows file
        // handle on an independent, already running thread so the simulated hold lasts 60 ms.
        var holder = new Thread(() =>
        {
            using var reader = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            locked.Set();
            saving.Wait();
            Thread.Sleep(60);
        }) { IsBackground = true };
        holder.Start();
        try
        {
            Assert.True(locked.Wait(TimeSpan.FromSeconds(10)));
            saving.Set();
            ConfigStore.Save(path, new ToolBoxConfig());
            Assert.Null(ConfigStore.Load(path).Error);
        }
        finally
        {
            saving.Set();
            holder.Join();
            Directory.Delete(dir, true);
        }
    }
}
