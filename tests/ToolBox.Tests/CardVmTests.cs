using ToolBox.Models;

namespace ToolBox.Tests;

public class CardVmTests
{
    static CardVm Card(string name = "Backup") =>
        new(new ScriptEntry { Name = name, Path = "x", Kind = ScriptKind.PowerShell }, null);

    [Fact]
    public void Adopting_copies_the_old_state()
    {
        var old = Card();
        old.State = RunState.Running;

        var fresh = Card();
        fresh.AdoptStateFrom(old);

        Assert.Equal(RunState.Running, fresh.State);
    }

    [Fact]
    public void A_state_set_on_the_old_card_reaches_the_new_card()
    {
        var old = Card();
        old.State = RunState.Running;
        var fresh = Card();
        fresh.AdoptStateFrom(old);

        old.State = RunState.Done;   // som när processen avslutas och ScriptRunner rapporterar till det gamla kortet

        Assert.Equal(RunState.Done, fresh.State);
    }

    [Fact]
    public void State_is_forwarded_through_a_chain_of_rebuilds()
    {
        var first = Card();
        first.State = RunState.Running;
        var middle = Card();
        middle.AdoptStateFrom(first);
        var last = Card();
        last.AdoptStateFrom(middle);

        first.State = RunState.Failed;

        Assert.Equal(RunState.Failed, middle.State);
        Assert.Equal(RunState.Failed, last.State);

        first.State = RunState.Idle;   // timern i ScriptRunner återställer det gamla kortet
        Assert.Equal(RunState.Idle, last.State);
    }

    [Fact]
    public void Adopting_an_idle_card_keeps_idle()
    {
        var old = Card();
        var fresh = Card();
        fresh.AdoptStateFrom(old);
        Assert.Equal(RunState.Idle, fresh.State);
    }
}
