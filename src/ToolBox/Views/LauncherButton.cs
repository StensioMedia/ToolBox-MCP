using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using ToolBox.Native;
using ToolBox.Services;
using Forms = System.Windows.Forms;

namespace ToolBox.Views;

/// <summary>
/// Knappen i aktivitetsfältet, direkt till vänster om systemfältet, som öppnar och stänger panelen.
/// Ser ut som en av Windows egna knappar i fältet: en orange verktygslåda utan egen bakgrund.
/// Fönstret tar aldrig fokus, så panelen hinner inte stängas av att man klickar på knappen.
/// </summary>
public sealed class LauncherButton : Window
{
    static readonly Color Orange = Color.FromRgb(0xFF, 0x8A, 0x3D);
    // Helt genomskinliga pixlar tar inte emot musen i ett genomskinligt fönster, så vilan är nästan genomskinlig.
    static readonly Brush RestBrush = Frozen(new SolidColorBrush(Color.FromArgb(0x01, 0xFF, 0xFF, 0xFF)));
    static readonly Brush HoverBrush = Frozen(new SolidColorBrush(Color.FromArgb(0x13, 0xFF, 0xFF, 0xFF)));

    readonly Border _plate;
    readonly Viewbox _icon;
    readonly Border _indicator;
    readonly DropShadowEffect _glow = new() { Color = Orange, BlurRadius = 10, ShadowDepth = 0, Opacity = 0.75 };
    bool _active;

    public event Action? Clicked;

    readonly Func<IntPtr> _findTaskbar;
    bool _probing;
    int _misses;
    int _generation;
    bool _embedRequested;
    public LauncherButton() : this(NativeMethods.Taskbar) { }

    internal LauncherButton(Func<IntPtr> findTaskbar)
    {
        _findTaskbar = findTaskbar;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Focusable = false;
        Topmost = true;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Width = ButtonPlacement.Width;
        Height = ButtonPlacement.Height;
        ToolTip = UiText.Get("TaskbarTip");

        _icon = new Viewbox { Width = 28, Height = 28, Child = ToolboxIcon() };
        _indicator = new Border
        {
            Width = 16, Height = 3, CornerRadius = new CornerRadius(1.5),
            Background = Frozen(new SolidColorBrush(Orange)),
            VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 2),
            Visibility = Visibility.Collapsed,
        };
        _plate = new Border
        {
            CornerRadius = new CornerRadius(4),
            Cursor = Cursors.Hand,
            Child = new Grid { Children = { _icon, _indicator } },
        };
        Content = _plate;
        Paint(hover: false);

        MouseEnter += (_, _) => Paint(hover: true);
        MouseLeave += (_, _) => Paint(hover: false);
        MouseLeftButtonDown += OnDown;
        MouseMove += OnMove;
        MouseLeftButtonUp += OnUp;
        MouseRightButtonUp += (_, _) =>
        {
            if (!Dragging && (Keyboard.Modifiers & ModifierKeys.Control) != 0) Moved?.Invoke(-1, -1);
        };
        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            NativeMethods.MakeNonActivating(hwnd);
            HwndSource.FromHwnd(hwnd)?.AddHook(NoActivateOnClick);
            HwndSource.FromHwnd(hwnd)?.AddHook(PlaceAfterDpiChange);
        };
    }

    /// <summary>
    /// Experiment: knappen är ett barnfönster i aktivitetsfältet. Då försvinner den inte bakom fältet när Sök eller
    /// Start är öppet. Ctrl+dra flyttar den då bara i sidled längs fältet, och läget sparas som TaskbarOffset.
    /// </summary>
    public bool Embedded { get; private set; }

    /// <summary>Verktygslådan på en rityta om 24x24: handtag, låda med tonövergång, lockkant och lås.</summary>
    static Canvas ToolboxIcon()
    {
        var handle = new Path
        {
            Data = Geometry.Parse("M8.5 9V6.6C8.5 5.7 9.2 5 10.1 5H13.9C14.8 5 15.5 5.7 15.5 6.6V9"),
            Stroke = Frozen(new SolidColorBrush(Color.FromRgb(0xFF, 0xB2, 0x7A))),
            StrokeThickness = 1.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
        };
        var body = new Rectangle
        {
            Width = 18, Height = 11, RadiusX = 2.6, RadiusY = 2.6,
            Fill = Frozen(new LinearGradientBrush(Color.FromRgb(0xFF, 0xA8, 0x66), Color.FromRgb(0xF0, 0x6A, 0x1C), 90)),
        };
        var lid = new Path
        {
            Data = Geometry.Parse("M3.8 13.2H20.2"),
            Stroke = Frozen(new SolidColorBrush(Color.FromArgb(0x59, 0x5A, 0x1E, 0x00))),
            StrokeThickness = 1.2,
        };
        var latch = new Rectangle
        {
            Width = 3.8, Height = 3.5, RadiusX = 1, RadiusY = 1,
            Fill = Frozen(new SolidColorBrush(Color.FromRgb(0xFF, 0xE6, 0xCF))),
        };
        Canvas.SetLeft(body, 3); Canvas.SetTop(body, 9);
        Canvas.SetLeft(latch, 10.1); Canvas.SetTop(latch, 11.5);
        return new Canvas { Width = 24, Height = 24, Children = { handle, body, lid, latch } };
    }

    static T Frozen<T>(T f) where T : Freezable { f.Freeze(); return f; }

    /// <summary>Sparat läge i pixlar från primära skärmens hörn, eller null för standardplatsen.</summary>
    public (int X, int Y)? CustomPos { get; set; }

    /// <summary>Anropas med nytt läge när knappen flyttats, eller (-1, -1) när den återställts.</summary>
    public event Action<int, int>? Moved;

    /// <summary>Sparat läge i aktivitetsfältet (avstånd från fältets högra kant i pixlar), eller null för standardplatsen.</summary>
    public int? TaskbarOffset { get; set; }

    /// <summary>Anropas med nytt avstånd från aktivitetsfältets högra kant när knappen dragits längs fältet.</summary>
    public event Action<int>? MovedInTaskbar;

    public bool Dragging { get; private set; }
    bool _pressed, _dragMoved;
    Point _grab;
    int _grabDx;   // inbäddad: avståndet i fysiska pixlar från knappens vänsterkant till muspekaren

    // Ctrl + dra flyttar knappen (inbäddad: bara i sidled längs aktivitetsfältet); ett vanligt klick öppnar panelen.
    void OnDown(object s, MouseButtonEventArgs e)
    {
        _pressed = true;
        Dragging = false;
        _dragMoved = false;
        if ((Keyboard.Modifiers & ModifierKeys.Control) == 0) return;
        Dragging = true;
        if (Embedded)
        {
            NativeMethods.GetCursorPos(out var p);
            _grabDx = NativeMethods.WindowRect(new WindowInteropHelper(this).Handle) is { } r ? p.X - r.Left : 0;
        }
        else _grab = e.GetPosition(this);
        CaptureMouse();
    }

    void OnMove(object s, MouseEventArgs e)
    {
        if (!Dragging || e.LeftButton != MouseButtonState.Pressed) return;
        NativeMethods.GetCursorPos(out var p);
        var dpi = VisualTreeHelper.GetDpi(this);
        _dragMoved = true;
        if (Embedded)
        {
            if (NativeMethods.WindowRect(NativeMethods.Taskbar()) is not { } tb) return;
            var offset = ButtonPlacement.OffsetFromRight(tb, p.X - _grabDx);
            var (x, y) = ButtonPlacement.ComputeInTaskbar(tb, offset, dpi.DpiScaleX);
            MoveInTaskbar(tb, x, y, dpi);
            return;
        }
        Left = p.X / dpi.DpiScaleX - _grab.X;
        Top = p.Y / dpi.DpiScaleY - _grab.Y;
    }

    void OnUp(object s, MouseButtonEventArgs e)
    {
        if (!_pressed) return;
        _pressed = false;
        if (!Dragging) { Clicked?.Invoke(); return; }
        Dragging = false;
        ReleaseMouseCapture();
        if (!_dragMoved) return;   // Ctrl+klick utan att dra: ingenting sparas
        if (Embedded)
        {
            if (NativeMethods.WindowRect(NativeMethods.Taskbar()) is { } tb &&
                NativeMethods.WindowRect(new WindowInteropHelper(this).Handle) is { } r)
                MovedInTaskbar?.Invoke(ButtonPlacement.OffsetFromRight(tb, r.Left));
            return;
        }
        var screen = Forms.Screen.PrimaryScreen ?? Forms.Screen.AllScreens[0];
        var dpi = VisualTreeHelper.GetDpi(this);
        Moved?.Invoke((int)(Left * dpi.DpiScaleX) - screen.Bounds.Left, (int)(Top * dpi.DpiScaleY) - screen.Bounds.Top);
    }

    /// <summary>Flyttar den inbäddade knappen till (x, y) i skärmpixlar. Barnfönster placeras relativt aktivitetsfältet.</summary>
    void MoveInTaskbar(PxRect taskbar, double x, double y, DpiScale dpi) =>
        NativeMethods.MoveChild(new WindowInteropHelper(this).Handle,
            (int)Math.Round(x) - taskbar.Left, (int)Math.Round(y) - taskbar.Top,
            (int)Math.Round(ButtonPlacement.Width * dpi.DpiScaleX), (int)Math.Round(ButtonPlacement.Height * dpi.DpiScaleY));

    const int WM_DPICHANGED_AFTERPARENT = 0x02E3;

    /// <summary>
    /// När skalningen ändras flyttar WPF ett barnfönster till (0, 0) i aktivitetsfältet, alltså längst till vänster.
    /// Lägg tillbaka knappen direkt efteråt i stället för att vänta på nästa kontroll.
    /// </summary>
    IntPtr PlaceAfterDpiChange(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_DPICHANGED_AFTERPARENT && Embedded)
            Dispatcher.BeginInvoke(() => { try { Place(); } catch (Exception ex) { _ = Task.Run(() => App.Log(ex)); } });
        return IntPtr.Zero;
    }

    const int WM_MOUSEACTIVATE = 0x0021, MA_NOACTIVATE = 3;

    /// <summary>Ett klick på knappen får aldrig flytta fokus från panelen, annars stängs panelen innan klicket hunnit räknas.</summary>
    static IntPtr NoActivateOnClick(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != WM_MOUSEACTIVATE) return IntPtr.Zero;
        handled = true;
        return new IntPtr(MA_NOACTIVATE);
    }

    /// <summary>När panelen är öppen lyser lådan svagt och ett orange streck syns under, som under ett program som körs.</summary>
    public void SetActive(bool active)
    {
        _active = active;
        Paint(IsMouseOver);
    }

    void Paint(bool hover)
    {
        _plate.Background = hover || _active ? HoverBrush : RestBrush;
        _indicator.Visibility = _active ? Visibility.Visible : Visibility.Collapsed;
        _icon.Effect = _active ? _glow : null;
    }

    /// <summary>Lägger knappen direkt till vänster om systemfältet och fönster dockade intill det, eller på den sparade platsen.</summary>
    public void Place(bool forceNativePosition = false)
    {
        if (Dragging) return;

        // När Sök eller Start är öppen döljer Windows aktivitetsfältets barnfönster (ResourceMonitor och knappen själv)
        // för uppräkningen. Då går det inte att se vad som ligger dockat, så knappen stannar där den är tills Sök stängs.
        if (Embedded && !NativeMethods.IsEnumeratedChild(NativeMethods.Taskbar(), new WindowInteropHelper(this).Handle))
            return;

        var screen = Forms.Screen.PrimaryScreen ?? Forms.Screen.AllScreens[0];
        var dpi = VisualTreeHelper.GetDpi(this);
        var b = screen.Bounds;
        var wa = screen.WorkingArea;

        // Inbäddad med ett läge från Ctrl+dra: där, men undan för fönster som andra program dockat i fältet.
        if (Embedded && TaskbarOffset is { } offset)
        {
            // Mitt i ett byte av skalning kan fältet en kort stund vara smalare än knappen: vänta då till nästa kontroll.
            if (NativeMethods.WindowRect(NativeMethods.Taskbar()) is not { } bar || bar.Width < ButtonPlacement.Width * dpi.DpiScaleX) return;
            var (ox, oy) = ButtonPlacement.ComputeInTaskbar(bar, offset, dpi.DpiScaleX, NativeMethods.OtherVisibleWindows());
            MoveInTaskbar(bar, ox, oy, dpi);
            return;
        }

        var custom = Embedded ? null : CustomPos;
        var (x, y) = ButtonPlacement.Compute(
            new PxRect(b.Left, b.Top, b.Right, b.Bottom),
            new PxRect(wa.Left, wa.Top, wa.Right, wa.Bottom),
            NativeMethods.TrayRect(), dpi.DpiScaleX, custom,
            custom is null ? NativeMethods.OtherVisibleWindows() : null);

        if (Embedded)
        {
            if (NativeMethods.WindowRect(NativeMethods.Taskbar()) is not { } tb) return;
            MoveInTaskbar(tb, x, y, dpi);
            return;
        }

        Left = x / dpi.DpiScaleX;
        Top = y / dpi.DpiScaleY;
        // SetParent changes coordinate spaces even when the cached WPF properties have the same values.
        if (forceNativePosition)
            NativeMethods.MoveTo(new WindowInteropHelper(this).Handle, (int)Math.Round(x), (int)Math.Round(y));
    }

    // Händelsedriven: lyfts direkt när z-ordningen ändras (aktivitetsfältet lyfter sig själv när man klickar),
    // plus en billig kontroll två gånger i sekunden som reserv.
    readonly DispatcherTimer _keepTimer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    readonly RaiseLimiter _limiter = new();
    NativeMethods.WinEventProc? _hookProc;   // måste leva så länge krokarna finns
    IntPtr[]? _hooks;

    public void StartKeepOnTop()
    {
        if (_hooks is not null) return;
        _keepTimer.Tick -= OnKeepTick;
        _keepTimer.Tick += OnKeepTick;
        _keepTimer.Start();
        _hookProc = (_, _, _, _, _, _, _) => BringToFront();
        _hooks = NativeMethods.HookZOrder(_hookProc);
    }

    public void StopKeepOnTop()
    {
        _generation++;
        _keepTimer.Stop();
        if (_hooks is null) return;
        NativeMethods.Unhook(_hooks);
        _hooks = null;
    }

    public void RequestEmbedding(bool enabled)
    {
        if (_embedRequested == enabled) return;
        _generation++;
        _misses = 0;
        _embedRequested = enabled;
        if (!enabled && Embedded)
            Detach(new WindowInteropHelper(this).Handle);
    }

    void Detach(IntPtr hwnd)
    {
        if (!NativeMethods.DetachFromTaskbar(hwnd)) return;
        Embedded = false;
        Place(forceNativePosition: true);
    }

    internal async Task<bool> UpdateEmbeddingAsync()
    {
        if (_probing) return false;
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return false;
        if (!_embedRequested)
        {
            if (Embedded) Detach(hwnd);
            return !Embedded;
        }

        _probing = true;
        var generation = _generation;
        try
        {
            var taskbar = _findTaskbar();
            var alive = await Task.Run(() => NativeMethods.Responds(taskbar));
            if (generation != _generation || hwnd != new WindowInteropHelper(this).Handle) return false;
            if (alive)
            {
                _misses = 0;
                if (!Embedded && taskbar == _findTaskbar())
                    Embedded = NativeMethods.EmbedInTaskbar(hwnd, taskbar);
                return true;
            }

            _misses = Math.Min(2, _misses + 1);
            if (_misses == 2 && Embedded) Detach(hwnd);
            return !Embedded;
        }
        finally { _probing = false; }
    }

    async void OnKeepTick(object? s, EventArgs e)
    {
        // Ett undantag i en DispatcherTimer stoppar timern för gott, och då placeras knappen aldrig om igen.
        try
        {
            if (!await UpdateEmbeddingAsync() || !_keepTimer.IsEnabled) return;
            // Systemfältet blir bredare när ikoner tillkommer, och dockade fönster kommer och går, så standardplatsen följer med.
            if (CustomPos is null || Embedded) Place();
            BringToFront();
        }
        catch (Exception ex) { _ = Task.Run(() => App.Log(ex)); }
    }

    /// <summary>
    /// Lyfter knappen bara när aktivitetsfältet faktiskt ligger ovanför den, så att den inte lägger sig över
    /// Start-menyn, snabbmenyer och andra fönster, och högst åtta gånger per sekund.
    /// </summary>
    public void BringToFront()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero || !IsVisible || Dragging || Embedded && (_probing || _misses > 0)) return;
        if (Embedded)
        {
            if (_limiter.TryAcquire(Environment.TickCount64)) NativeMethods.RaiseChildIfCovered(hwnd);
            return;
        }
        if (!NativeMethods.TaskbarAbove(hwnd)) return;
        if (_limiter.TryAcquire(Environment.TickCount64)) NativeMethods.RaiseTopmost(hwnd);
    }
}
