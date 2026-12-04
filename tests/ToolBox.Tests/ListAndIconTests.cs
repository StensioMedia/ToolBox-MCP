using ToolBox.Models;
using ToolBox.Services;

namespace ToolBox.Tests;

public class ListAndIconTests
{
    static CardVm Card(string name, string category, bool fav = false, string icon = "", ScriptKind kind = ScriptKind.Program) =>
        new(new ScriptEntry { Name = name, Category = category, Favorite = fav, Icon = icon, Kind = kind, Path = "x" }, null);

    static List<CardVm> Sample() => new()
    {
        Card("Terminal", "System", fav: true),
        Card("Utforskaren", "System", fav: true),
        Card("Aktivitetshanteraren", "System"),
        Card("GitHub", "Länkar"),
        Card("Backup", "Skript"),
    };

    [Fact]
    public void Favorites_come_first_and_are_not_repeated_in_their_category()
    {
        var rows = ListBuilder.Build(Sample(), "");
        Assert.Equal(ListBuilder.FavoritesLabel, rows[0].Label);
        Assert.Equal(new[] { "Terminal", "Utforskaren" }, rows.Skip(1).Take(2).Select(r => r.Card!.Name));
        Assert.Single(rows, r => r.Card?.Name == "Terminal");
    }

    [Fact]
    public void Other_categories_follow_alphabetically_as_headers()
    {
        var headers = ListBuilder.Build(Sample(), "").Where(r => r.IsHeader).Select(r => r.Label).ToList();
        Assert.Equal(new[] { ListBuilder.FavoritesLabel, "LÄNKAR", "SKRIPT", "SYSTEM" }, headers);
    }

    [Fact]
    public void Query_filters_by_name_and_category_and_drops_empty_groups()
    {
        var rows = ListBuilder.Build(Sample(), "skr");
        Assert.Equal(new[] { "SKRIPT", "Backup" }, rows.Select(r => r.Label));

        var byName = ListBuilder.Build(Sample(), "git");
        Assert.Equal(new[] { "LÄNKAR", "GitHub" }, byName.Select(r => r.Label));
    }

    [Fact]
    public void Empty_result_gives_no_rows() =>
        Assert.Empty(ListBuilder.Build(Sample(), "finns-inte"));

    [Fact]
    public void Selection_skips_headers_and_stops_at_the_ends()
    {
        var rows = ListBuilder.Build(Sample(), "");
        var first = ListBuilder.FirstItem(rows);
        Assert.False(rows[first].IsHeader);

        var i = first;
        var seen = new List<string>();
        for (var n = 0; n < 20; n++)
        {
            var next = ListBuilder.Move(rows, i, +1);
            if (next == i) break;
            i = next;
            Assert.False(rows[i].IsHeader);
            seen.Add(rows[i].Card!.Name);
        }
        Assert.Equal("Aktivitetshanteraren", seen.Last());   // sista raden, sorterad under SYSTEM
        Assert.Equal(first, ListBuilder.Move(rows, first, -1));  // uppåt från första stannar
    }

    [Fact]
    public void Move_on_empty_list_is_safe()
    {
        Assert.Equal(-1, ListBuilder.Move(new List<RowVm>(), -1, +1));
        Assert.Equal(-1, ListBuilder.FirstItem(new List<RowVm>()));
    }

    [Theory]
    [InlineData("terminal", true)]
    [InlineData("FILM", true)]
    [InlineData("film", true)]
    [InlineData("🐍", false)]
    [InlineData("", false)]
    public void Icon_names_resolve_case_insensitively(string name, bool known) =>
        Assert.Equal(known, IconCatalog.GetGeometry(name) is not null);

    [Fact]
    public void Every_kind_has_a_default_icon()
    {
        foreach (var kind in Enum.GetValues<ScriptKind>())
            Assert.NotNull(IconCatalog.GetGeometry(IconCatalog.DefaultFor(kind)));
    }

    [Fact]
    public void Cards_share_a_frozen_builtin_icon()
    {
        var first = Card("a", "c", icon: "film").IconGeometry!;
        Assert.True(first.IsFrozen);
        Assert.Same(first, Card("b", "c", icon: " FILM ").IconGeometry);
    }

    [Fact]
    public void Card_uses_vector_for_names_text_for_emoji_and_default_otherwise()
    {
        Assert.NotNull(Card("a", "c", icon: "film").IconGeometry);
        Assert.Equal("🐍", Card("a", "c", icon: "🐍").IconText);
        Assert.Null(Card("a", "c", icon: "🐍").IconGeometry);
        Assert.NotNull(Card("a", "c", kind: ScriptKind.PowerShell).IconGeometry);
    }
}

public class ScaleTests
{
    [Theory]
    [InlineData(110, 1.0)]
    [InlineData(100, 100 / 110.0)]
    [InlineData(90, 90 / 110.0)]
    [InlineData(75, 100 / 110.0)]   // okänt värde blir 100 procent
    [InlineData(0, 100 / 110.0)]
    public void Scale_factor_is_relative_to_the_110_percent_design(int percent, double expected) =>
        Assert.Equal(expected, ToolBox.Services.ThemeService.ScaleFactor(percent), 6);

    [Fact]
    public void Default_scale_is_100_percent_and_old_configs_load() =>
        Assert.Equal(100, ToolBox.Services.ConfigFormat.Parse("""{ "scripts": [] }""").Config.Settings.Scale);
}
