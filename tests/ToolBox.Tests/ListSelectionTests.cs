using ToolBox.Models;
using ToolBox.Services;

namespace ToolBox.Tests;

public class ListSelectionTests
{
    [Fact]
    public void Refilter_keeps_the_selected_entry_and_reselects_when_it_disappears()
    {
        var list = new ListBuilder();
        var first = new ScriptEntry { Name = "A page", Kind = ScriptKind.Url, Path = "https://a.example" };
        var second = new ScriptEntry { Name = "B page", Kind = ScriptKind.Url, Path = "https://b.example" };
        list.RebuildCards([first, second]);
        list.Filter("");
        list.Select(list.Rows.FindIndex(r => r.Card?.Entry == second));
        list.Filter("page");
        Assert.Same(second, list.SelectedCard?.Entry);
        list.Filter("A page");
        Assert.Same(first, list.SelectedCard?.Entry);
        list.Filter("absent");
        Assert.Equal(-1, list.SelectedIndex);
        Assert.Null(list.SelectedCard);
    }

    [Fact]
    public void Rebuilding_a_list_forwards_later_process_status_to_the_new_card()
    {
        var list = new ListBuilder();
        var entry = new ScriptEntry { Name = "Site", Kind = ScriptKind.Url, Path = "https://example.org" };
        list.RebuildCards([entry]);
        list.Filter("");
        var old = list.SelectedCard!;
        old.State = RunState.Running;
        list.RebuildCards([entry]);
        list.Filter("");
        Assert.Equal(RunState.Running, list.SelectedCard?.State);
        old.State = RunState.Done;
        Assert.Equal(RunState.Done, list.SelectedCard?.State);
    }
}
