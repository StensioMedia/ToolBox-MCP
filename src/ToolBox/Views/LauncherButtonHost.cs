using System.Windows.Threading;

namespace ToolBox.Views;

/// <summary>Isolate Explorer's attached input queue from panel I/O, shell dialogs and process launches.</summary>
internal sealed class LauncherButtonHost
{
    readonly Dispatcher _dispatcher;
    LauncherButton? _button;
    bool _closed;
    public event Action? Clicked;
    public event Action<int, int>? Moved;
    public event Action<int>? MovedInTaskbar;

    internal LauncherButtonHost(Dispatcher panel)
    {
        var ready = new TaskCompletionSource<Dispatcher>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            var dispatcher = Dispatcher.CurrentDispatcher;
            dispatcher.UnhandledException += (_, args) =>
            {
                args.Handled = true;
                var error = args.Exception;
                _ = Task.Run(() => App.Log(error));
            };
            ready.SetResult(dispatcher);
            Dispatcher.Run();
        }) { IsBackground = true, Name = "ToolBox taskbar button" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        _dispatcher = ready.Task.GetAwaiter().GetResult();

        // Both directions use asynchronous dispatch. Neither window waits for the other's message pump.
        void OnPanel(Action action) => panel.BeginInvoke(() => { if (!_closed) action(); });
        _dispatcher.BeginInvoke(() =>
        {
            _button = new LauncherButton();
            _button.Clicked += () => OnPanel(() => Clicked?.Invoke());
            _button.Moved += (x, y) => OnPanel(() => Moved?.Invoke(x, y));
            _button.MovedInTaskbar += offset => OnPanel(() => MovedInTaskbar?.Invoke(offset));
        });
    }

    public void Show(bool embed, (int, int)? position, int? offset, bool active) =>
        _dispatcher.BeginInvoke(() =>
        {
            if (_button is not { } button) return;
            button.CustomPos = position;
            button.TaskbarOffset = offset;
            button.RequestEmbedding(embed);
            if (!button.IsVisible) button.Show();
            button.Place();
            button.SetActive(active);
            button.StartKeepOnTop();
        });

    public void Place() => _dispatcher.BeginInvoke(() => _button?.Place());
    public void SetActive(bool active) => _dispatcher.BeginInvoke(() => _button?.SetActive(active));

    public void Close()
    {
        if (_closed) return;
        _closed = true;
        _dispatcher.BeginInvoke(() =>
        {
            _button?.StopKeepOnTop();
            try { _button?.Close(); }
            catch (InvalidOperationException) { /* Explorer may already have destroyed its child. */ }
            finally { _dispatcher.BeginInvokeShutdown(DispatcherPriority.Background); }
        });
    }
}
