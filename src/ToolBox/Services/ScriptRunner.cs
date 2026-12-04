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
            if (proc is null) { Finish(card, RunState.Started); return; }

            proc.Exited += (_, _) =>
            {
                var state = StateAfterExit(proc);
                proc.Dispose();
                Application.Current?.Dispatcher.BeginInvoke(() => Finish(card, state));
            };
            try { proc.EnableRaisingEvents = true; }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or NotSupportedException)
            {
                proc.Dispose();
                Finish(card, RunState.Started);
            }
        }
        catch (Win32Exception) { Fail(card); }      // t.ex. saknad fil eller avbruten UAC
        catch (InvalidOperationException) { Fail(card); }
        catch (ArgumentException) { Fail(card); }
    }

    internal static RunState StateAfterExit(Process process)
    {
        try { return process.ExitCode == 0 ? RunState.Done : RunState.Failed; }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or NotSupportedException)
        {
            return RunState.Started;
        }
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
