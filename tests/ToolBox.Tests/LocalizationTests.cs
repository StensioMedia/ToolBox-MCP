using System.Collections;
using System.Globalization;
using System.Resources;
using ToolBox.Services;

namespace ToolBox.Tests;

public class LocalizationTests
{
    [Theory]
    [InlineData("Allmänt", "General", "Allmänt")]
    [InlineData("General", "Allmänt", "General")]
    [InlineData("Team", "General", "General")]
    public void New_entries_reuse_an_existing_default_category(string existing, string preferred, string expected) =>
        Assert.Equal(expected, ConfigStore.CategoryForNewEntry([new ToolBox.Models.ScriptEntry { Category = existing }], preferred));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void English_and_Swedish_resource_keys_match(bool desktop)
    {
        var manager = desktop ? UiText.Resources
            : new ResourceManager("ToolBox.Core.Resources.Strings", typeof(ConfigFormat).Assembly);
        var english = manager.GetResourceSet(CultureInfo.InvariantCulture, true, false)!;
        var swedish = manager.GetResourceSet(CultureInfo.GetCultureInfo("sv"), true, false)!;
        var keys = english.Cast<DictionaryEntry>().Select(item => (string)item.Key).Order().ToArray();
        Assert.NotEmpty(keys);
        Assert.Equal(keys, swedish.Cast<DictionaryEntry>().Select(item => (string)item.Key).Order().ToArray());
        foreach (var key in keys)
        {
            var en = english.GetString(key);
            var sv = swedish.GetString(key);
            Assert.False(string.IsNullOrWhiteSpace(en));
            Assert.False(string.IsNullOrWhiteSpace(sv));
            Assert.Equal(System.Text.CompositeFormat.Parse(en!).MinimumArgumentCount,
                System.Text.CompositeFormat.Parse(sv!).MinimumArgumentCount);
        }
    }

    [Theory]
    [InlineData("auto", "sv-FI", "sv")]
    [InlineData(null, "de-DE", "en")]
    [InlineData("en", "sv-SE", "en")]
    [InlineData("sv", "en-GB", "sv")]
    public void Language_selection_respects_the_override_and_Windows_language(string? setting, string windows, string expected) =>
        Assert.Equal(expected, UiText.Resolve(setting, CultureInfo.GetCultureInfo(windows)).Name);
}
