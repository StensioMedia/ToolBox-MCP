using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using ToolBox.Models;

namespace ToolBox.Services;

/// <summary>Startar varje script i en egen process så att panelen aldrig påverkas av dem.</summary>
public static class ScriptRunner
{
    public static void Run(CardVm card, bool forceAdmin = false)
    {
        if (card.State == RunState.Running && card.Entry.Kind is not ScriptKind.Program) return;

        LaunchSpec spec;
        try { spec = CommandBuilder.Build(card.Entry); }
        catch { Fail(card); return; }

        try
        {
            card.State = RunState.Running;
            var proc = Process.Start(spec.StartInfo(forceAdmin));
            if (proc is null) { Finish(card, RunState.Done); return; }

            proc.Exited += (_, _) =>
            {
                int code;
                try { code = proc.ExitCode; } catch { code = 0; }
                proc.Dispose();
                Application.Current?.Dispatcher.BeginInvoke(() => Finish(card, code == 0 ? RunState.Done : RunState.Failed));
            };
            proc.EnableRaisingEvents = true;
        }
        catch (Win32Exception) { Fail(card); }      // t.ex. saknad fil eller avbruten UAC
        catch (InvalidOperationException) { Fail(card); }
        catch (ArgumentException) { Fail(card); }
    }

    static void Fail(CardVm card) => Finish(card, RunState.Failed);

    static void Finish(CardVm card, RunState state)
    {
        card.State = state;
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        t.Tick += (_, _) => { t.Stop(); if (card.State == state) card.State = RunState.Idle; };
        t.Start();
    }
}
