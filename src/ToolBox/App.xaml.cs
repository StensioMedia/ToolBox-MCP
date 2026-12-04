using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows;
using ToolBox.Services;
using ToolBox.Views;
using Forms = System.Windows.Forms;

namespace ToolBox;

public partial class App : Application
{
    Mutex? _single;
    EventWaitHandle? _showSignal;
    Forms.NotifyIcon? _tray;
    MainWindow? _window;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.Length > 0 && e.Args[0] == BatchLauncher.Switch)
        {
            Shutdown(BatchLauncher.Run(e.Args));
            return;
        }
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        _single = new Mutex(true, @"Local\ToolBox.Single", out var first);
        _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\ToolBox.Show");
        if (!first)
        {
            _showSignal.Set();   // be den redan körande instansen att visa sig
            Shutdown();
            return;
        }

        DispatcherUnhandledException += (_, args) =>
        {
            Log(args.Exception);
            args.Handled = true;   // ett fel i gränssnittet ska inte ta ner panelen
        };

        UiText.Apply("auto");
        ThemeService.Apply(new ToolBox.Models.Settings());
        _window = new MainWindow();

        // Trayn och vänttråden först: blir något fel längre fram går appen ändå att öppna och avsluta.
        BuildTray();
        var signal = _showSignal;
        var waiter = new Thread(() =>
        {
            while (signal.WaitOne()) Dispatcher.BeginInvoke(() => _window?.OpenAnimated());
        }) { IsBackground = true };
        waiter.Start();

        try
        {
            _window.Initialize();
        }
        catch (Exception ex)
        {
            Log(ex);
            _window.ShowError(UiText.Format("StartupError", ex.Message));
        }

        // Efter några timmar utan att panelen öppnats har Windows annars flyttat ut en del av programmet till
        // växlingsfilen, och då tar nästa öppning en till två sekunder i stället för en tiondel. Golvet ligger
        // över det programmet brukar använda (230–290 MB), så allt får ligga kvar. Det reserverar inget utöver det.
        if (!Native.NativeMethods.KeepInMemory(ReserveMB << 20))
            Log(new System.ComponentModel.Win32Exception());
    }

    const long ReserveMB = 320;

    void BuildTray()
    {
        var menu = new Forms.ContextMenuStrip();
        var open = menu.Items.Add(UiText.Get("Open"), null, (_, _) => _window?.OpenAnimated());
        var edit = menu.Items.Add(UiText.Get("EditConfig"), null, (_, _) => Views.MainWindow.OpenInEditor(ConfigStore.DefaultPath));
        var auto = new Forms.ToolStripMenuItem(UiText.Get("StartWindows")) { CheckOnClick = true };
        auto.Click += (_, _) => _window?.SetConfigFlag(s => s.Autostart = auto.Checked);
        menu.Items.Add(auto);
        menu.Items.Add(new Forms.ToolStripSeparator());
        var quit = menu.Items.Add(UiText.Get("Quit"), null, (_, _) => Shutdown());

        menu.Opening += (_, _) =>
        {
            open.Text = UiText.Get("Open");
            edit.Text = UiText.Get("EditConfig");
            auto.Text = UiText.Get("StartWindows");
            quit.Text = UiText.Get("Quit");
            auto.Checked = _window?.Config.Settings.Autostart ?? false;
        };

        _tray = new Forms.NotifyIcon
        {
            Icon = ExeIcon() ?? MakeIcon(),
            Text = "ToolBox",
            Visible = true,
            ContextMenuStrip = menu,
        };
        _tray.MouseClick += (_, args) =>
        {
            if (args.Button == Forms.MouseButtons.Left) _window?.Toggle();
        };
    }

    static Icon? ExeIcon()
    {
        try { return Environment.ProcessPath is { } p ? Icon.ExtractAssociatedIcon(p) : null; }
        catch { return null; }
    }

    /// <summary>Ritar tray-ikonen i koden så att programmet inte behöver några bildfiler.</summary>
    static Icon MakeIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var path = new GraphicsPath();
            path.AddArc(0, 0, 12, 12, 180, 90);
            path.AddArc(19, 0, 12, 12, 270, 90);
            path.AddArc(19, 19, 12, 12, 0, 90);
            path.AddArc(0, 19, 12, 12, 90, 90);
            path.CloseFigure();
            using var fill = new LinearGradientBrush(new Rectangle(0, 0, 32, 32),
                Color.FromArgb(0, 120, 212), Color.FromArgb(120, 80, 230), 45f);
            g.FillPath(fill, path);
            using var white = new SolidBrush(Color.White);
            foreach (var (x, y) in new[] { (6, 6), (18, 6), (6, 18), (18, 18) })
                g.FillRectangle(white, x, y, 8, 8);
        }
        var h = bmp.GetHicon();
        return Icon.FromHandle(h);
    }

    internal static void Log(Exception ex)
    {
        try
        {
            var dir = Path.GetDirectoryName(ConfigStore.DefaultPath)!;
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "error.log"), $"{DateTime.Now:s} {ex}\n\n");
        }
        catch { }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_tray is not null) { _tray.Visible = false; _tray.Dispose(); }
        base.OnExit(e);
    }
}
