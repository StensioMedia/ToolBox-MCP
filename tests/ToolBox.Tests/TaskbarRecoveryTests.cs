using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;
using ToolBox.Models;
using ToolBox.Views;

namespace ToolBox.Tests;

// This fixture intentionally stops one message pump and measures another on a shared Windows runner.
[CollectionDefinition("Taskbar recovery", DisableParallelization = true)]
public sealed class TaskbarRecoveryCollection { }

[Collection("Taskbar recovery")]
public class TaskbarRecoveryTests
{
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetWindowLong(IntPtr hwnd, int index);

    [Fact]
    public void Older_settings_enable_embedding_by_default() => Assert.True(new Settings().EmbedButton);

    [Fact]
    public async Task Unresponsive_parent_detaches_after_two_probes_and_recovers()
    {
        using var parentThread = new WindowThread();
        using var buttonThread = new WindowThread();
        using var resume = new ManualResetEventSlim();
        using var paused = new ManualResetEventSlim();
        var parent = await parentThread.Dispatcher.InvokeAsync(() => new HwndSource(new HwndSourceParameters("ToolBox test taskbar")
        {
            Width = 10, Height = 10, WindowStyle = unchecked((int)0x80000000),
        }));
        var taskbar = await parentThread.Dispatcher.InvokeAsync(() => parent.Handle);
        var button = await buttonThread.Dispatcher.InvokeAsync(() => new LauncherButton(() => taskbar) { CustomPos = (117, 39) });
        var hwnd = await buttonThread.Dispatcher.InvokeAsync(() => new WindowInteropHelper(button).EnsureHandle());
        async Task Probe()
        {
            var operation = buttonThread.Dispatcher.InvokeAsync(button.UpdateEmbeddingAsync);
            await operation.Task.Unwrap().WaitAsync(TimeSpan.FromSeconds(12));
        }
        try
        {
            await buttonThread.Dispatcher.InvokeAsync(() => button.RequestEmbedding(true));
            await Probe();
            Assert.Equal(taskbar, GetAncestor(hwnd, 1));
            var block = parentThread.Dispatcher.InvokeAsync(() =>
            {
                paused.Set();
                // Only this test window's message pump is paused.
                var deadline = Environment.TickCount64 + 60000;
                while (!resume.IsSet && Environment.TickCount64 < deadline) Thread.Sleep(10);
            });
            Assert.True(paused.Wait(TimeSpan.FromSeconds(12)));
            await Probe();
            Assert.Equal(taskbar, GetAncestor(hwnd, 1));
            await Probe();
            Assert.NotEqual(taskbar, GetAncestor(hwnd, 1));
            Assert.True((GetWindowLong(hwnd, -16) & unchecked((int)0x80000000)) != 0);
            var rect = ToolBox.Native.NativeMethods.WindowRect(hwnd);
            Assert.Equal(117, rect?.Left);
            Assert.Equal(39, rect?.Top);
            Assert.False(block.Task.IsCompleted);
            resume.Set();
            await block;
            await Probe();
            Assert.Equal(taskbar, GetAncestor(hwnd, 1));

            await buttonThread.Dispatcher.InvokeAsync(() => button.RequestEmbedding(false));
            await Probe();
            Assert.NotEqual(taskbar, GetAncestor(hwnd, 1));
        }
        finally
        {
            resume.Set();
            await buttonThread.Dispatcher.InvokeAsync(button.Close);
            await parentThread.Dispatcher.InvokeAsync(parent.Dispose);
        }
    }

    sealed class WindowThread : IDisposable
    {
        readonly Thread _thread;
        public Dispatcher Dispatcher { get; }

        public WindowThread()
        {
            var ready = new TaskCompletionSource<Dispatcher>(TaskCreationOptions.RunContinuationsAsynchronously);
            _thread = new Thread(() =>
            {
                ready.SetResult(Dispatcher.CurrentDispatcher);
                Dispatcher.Run();
            }) { IsBackground = true };
            _thread.SetApartmentState(ApartmentState.STA);
            _thread.Start();
            Dispatcher = ready.Task.GetAwaiter().GetResult();
        }

        public void Dispose()
        {
            Dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);
            Assert.True(_thread.Join(TimeSpan.FromSeconds(5)));
        }
    }
}
