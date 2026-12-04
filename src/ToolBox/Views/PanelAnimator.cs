using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ToolBox.Native;
using ToolBox.Services;
using Forms = System.Windows.Forms;

namespace ToolBox.Views;

internal sealed class PanelAnimator(MainWindow window)
{
    const double PanelGap = 12, MaxPanelHeight = 740;
    const int SlideMs = 230;

    double _targetLeft, _slide;
    System.Drawing.Rectangle _workArea;
    double _panelScale = 1.0;   // skalningen för skärmen panelen öppnats på (1.0 = 100 %)
    public bool IsOpen { get; private set; }
    public bool Closing { get; private set; }

    public double AnimFactor => window.Config.Settings.Animation switch { "Off" => 0, "Fast" => 0.6, "Slow" => 1.7, _ => 1 };

    public TimeSpan Dur(double ms) => TimeSpan.FromMilliseconds(ms * AnimFactor);

    public void RepositionIfOpen()
    {
        if (!IsOpen || Closing) return;
        Position();
        window.BeginAnimation(Window.LeftProperty, null);
        window.Left = _targetLeft;
    }

    /// <summary>Fast höjd, eller med dold rullist så hög som listan kräver (högst skärmens höjd). Nederkanten ligger kvar.</summary>
    public void ApplyHeight()
    {
        var k = ThemeService.ScaleFactor(window.Config.Settings.Scale);
        var h = MaxPanelHeight * k;
        if (window.Config.Settings.HideScrollbar && !window.Overlays.IsOpen)
        {
            window.Root.Measure(new Size(window.Width, double.PositiveInfinity));
            h = Math.Max(window.Root.DesiredSize.Height, 220 * k);
        }
        var wa = new PxRect(_workArea.Left, _workArea.Top, _workArea.Right, _workArea.Bottom);
        var place = PanelPlacement.Compute(wa, _panelScale, h, PanelGap);
        window.Height = place.Height;
        window.Top = place.Top;
    }

    void Position()
    {
        NativeMethods.GetCursorPos(out var pt);
        var screen = Forms.Screen.FromPoint(new System.Drawing.Point(pt.X, pt.Y));
        var wa = _workArea = screen.WorkingArea;

        // Räkna med skalningen för skärmen panelen öppnas på, inte den den låg på senast. Har skärmarna olika skalning
        // flyttas den dolda panelen dit först, så att Windows och WPF byter skalning innan läget räknas ut och
        // panelen visas – inte mitt i glidningen.
        _panelScale = NativeMethods.ScaleAt(wa.Left + wa.Width / 2, wa.Top + wa.Height / 2);

        // Glidningen när panelen stängdes håller kvar window.Left på förra skärmen. Så länge den gör det skriver WPF tillbaka
        // det läget vid varje ändring, och panelen hoppar tillbaka dit och får den skärmens skalning igen.
        window.BeginAnimation(Window.LeftProperty, null);
        if (Math.Abs(VisualTreeHelper.GetDpi(window).DpiScaleX - _panelScale) > 0.01)
        {
            int mx = wa.Left + wa.Width / 4, my = wa.Top + wa.Height / 4;
            NativeMethods.MoveTo(new WindowInteropHelper(window).EnsureHandle(), mx, my);
            // WPF uppdaterar inte heller window.Left och window.Top efter flytten, och skulle annars skriva tillbaka sina gamla värden.
            window.Left = mx / _panelScale;
            window.Top = my / _panelScale;
        }

        ApplyHeight();
        _targetLeft = PanelPlacement.Compute(new PxRect(wa.Left, wa.Top, wa.Right, wa.Bottom), _panelScale, window.Height, PanelGap).Left;

        // Finns en skärm till vänster skulle panelen synas där under glidningen, så då glider den kort.
        var hasLeftNeighbour = Forms.Screen.AllScreens.Any(s => s != screen && s.Bounds.Right == screen.Bounds.Left);
        _slide = hasLeftNeighbour ? 36 : window.Width + PanelGap;
    }

    public void OpenAnimated()
    {
        if (IsOpen && !Closing) return;
        if (!OpenTiming.Running) OpenTiming.Begin(-1);
        IsOpen = true;
        Closing = false;
        window.SetButtonActive(true);

        if (window.Overlays.IsOpen) window.Overlays.Show(null);
        Position();
        OpenTiming.Mark("läge");
        window.SearchBox.Clear();
        window.Refresh();   // bygger om raderna så att de tonar in igen
        OpenTiming.Mark("lista");

        window.BeginAnimation(Window.LeftProperty, null);
        window.Root.BeginAnimation(Window.OpacityProperty, null);
        window.Left = _targetLeft - _slide;
        window.Root.Opacity = AnimFactor == 0 ? 1 : 0;
        window.Show();
        OpenTiming.Mark("visa");
        var hwnd = new WindowInteropHelper(window).Handle;
        NativeMethods.RoundCorners(hwnd);

        if (AnimFactor == 0)
        {
            window.Left = _targetLeft;
        }
        else
        {
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            window.BeginAnimation(Window.LeftProperty, new DoubleAnimation(_targetLeft - _slide, _targetLeft, Dur(SlideMs)) { EasingFunction = ease });
            window.Root.BeginAnimation(Window.OpacityProperty, new DoubleAnimation(0, 1, Dur(150)));
        }

        window.Activate();
        NativeMethods.ForceForeground(hwnd);
        window.SearchBox.Focus();
        Keyboard.Focus(window.SearchBox);
        OpenTiming.Mark("fokus");

        // Mätningen slutar när den andra bildrutan efter visningen ritas, då syns panelen på skärmen.
        var frames = 0;
        void OnFrame(object? s, EventArgs e)
        {
            if (++frames == 1) { OpenTiming.Mark("bild1"); return; }
            CompositionTarget.Rendering -= OnFrame;
            OpenTiming.End();
        }
        CompositionTarget.Rendering += OnFrame;
    }

    public void CloseAnimated()
    {
        if (!IsOpen || Closing) return;
        Closing = true;
        window.SetButtonActive(false);

        void Finish()
        {
            if (!Closing) return;   // öppnades igen under tiden
            window.Hide();
            IsOpen = false;
            Closing = false;
        }

        if (AnimFactor == 0) { Finish(); return; }

        var ease = new CubicEase { EasingMode = EasingMode.EaseIn };
        var slide = new DoubleAnimation(window.Left, _targetLeft - _slide, Dur(170)) { EasingFunction = ease };
        slide.Completed += (_, _) => Finish();
        window.BeginAnimation(Window.LeftProperty, slide);
        window.Root.BeginAnimation(Window.OpacityProperty, new DoubleAnimation(window.Root.Opacity, 0, Dur(150)));
    }
}
