using ToolBox.Models;

namespace ToolBox.Tests;

public class CardVmTests
{
    static CardVm Card(string name = "Backup") =>
        new(new ScriptEntry { Name = name, Path = "x", Kind = ScriptKind.PowerShell }, null);

    [Theory]
    [InlineData(0, RunState.Done)]
    [InlineData(7, RunState.Failed)]
    public void Confirmed_exit_code_determines_state(int code, RunState expected)
    {
        var info = new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"),
            $"/d /c exit {code}") { UseShellExecute = false, CreateNoWindow = true };
        using var process = System.Diagnostics.Process.Start(info)!;
        Assert.True(process.WaitForExit(10000));
        Assert.Equal(expected, ToolBox.Services.ScriptRunner.StateAfterExit(process));
    }

    [Fact]
    public void Unavailable_exit_code_shows_the_neutral_marker()
    {
        using var unavailable = new System.Diagnostics.Process();
        var card = new CardVm(new ScriptEntry(), null);
        var changed = new List<string?>();
        card.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        card.State = ToolBox.Services.ScriptRunner.StateAfterExit(unavailable);

        Assert.Contains(nameof(CardVm.IsStarted), changed);
        Assert.True(card.IsStarted);
        Assert.False(card.IsDone);
        Assert.False(card.IsFailed);
    }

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
