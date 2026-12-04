namespace ToolBox.Services;

/// <summary>En rektangel i fysiska pixlar, som Windows anger fönster och skärmar.</summary>
public readonly record struct PxRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;
    public int Height => Bottom - Top;

    public bool Contains(PxRect r) => r.Left >= Left && r.Top >= Top && r.Right <= Right && r.Bottom <= Bottom;
}

/// <summary>
/// Var knappen vid aktivitetsfältet ska ligga. Ren uträkning i fysiska pixlar, så att den går att testa
/// utan Windows: standardplatsen är direkt till vänster om systemfältet, så att knappen aldrig täcker
/// Start eller Widgets oavsett om fältet är centrerat eller vänsterjusterat.
/// </summary>
public static class ButtonPlacement
{
    /// <summary>Knappens storlek vid 100 %, lite större än en knapp i Windows aktivitetsfält så att lådan syns tydligt.</summary>
    public const double Width = 48, Height = 44;

    const double TrayGap = 4, EdgeGap = 8, FallbackFromRight = 200, AdjacentGap = 16;

    /// <summary>
    /// Läget efter Ctrl+dra längs aktivitetsfältet: sparat som avstånd från fältets högra kant (som ResourceMonitor gör),
    /// så att knappen ligger kvar på samma plats i förhållande till klockan även om skärmen eller fältet ändras.
    /// Knappen hålls inom fältet och centreras i höjdled. Hamnar läget på, eller tätt intill, ett fönster som ett annat
    /// program dockat i fältet (som ResourceMonitor) viker knappen undan till vänster om det, med samma mellanrum som
    /// standardplatsen, eftersom de fönstren flyttar sig när systemfältet växer.
    /// </summary>
    /// <param name="docked">Andra synliga fönster. Bara de som ligger i aktivitetsfältet räknas.</param>
    /// <returns>Knappens övre vänstra hörn i fysiska pixlar.</returns>
    public static (double X, double Y) ComputeInTaskbar(PxRect taskbar, int offsetFromRight, double dpiScale,
        IReadOnlyList<PxRect>? docked = null)
    {
        var w = Width * dpiScale;
        var h = Height * dpiScale;
        // Inte Math.Clamp: mitt i ett byte av skalning kan fältet en kort stund vara smalare än knappen, och då kastar Clamp.
        var x = Math.Max(Math.Min(taskbar.Right - (double)offsetFromRight, taskbar.Right - w), taskbar.Left);

        if (docked is not null)
        {
            var gap = TrayGap * dpiScale;
            var inBar = docked.Where(d => taskbar.Contains(d) && d.Width > 0 && d.Width < taskbar.Width / 2).ToList();
            for (var moved = true; moved;)
            {
                moved = false;
                foreach (var d in inBar)
                {
                    if (x + w + gap > d.Left && x < d.Right + gap)
                    {
                        x = d.Left - w - gap;
                        moved = true;
                    }
                }
            }
            x = Math.Max(x, taskbar.Left);
        }

        return (x, taskbar.Top + (taskbar.Height - h) / 2);
    }

    /// <summary>Avståndet från aktivitetsfältets högra kant till knappens vänsterkant, i fysiska pixlar.</summary>
    public static int OffsetFromRight(PxRect taskbar, double buttonLeft) => (int)Math.Round(taskbar.Right - buttonLeft);

    /// <param name="screen">Skärmen knappen ligger på.</param>
    /// <param name="work">Skärmens arbetsyta, alltså utan aktivitetsfältet.</param>
    /// <param name="tray">Systemfältet (klocka, ljud med mera), eller null om det inte gick att hitta.</param>
    /// <param name="dpiScale">1.0 vid 100 %, 1.5 vid 150 %.</param>
    /// <param name="custom">Sparad plats relativt skärmens övre vänstra hörn, eller null.</param>
    /// <param name="docked">Andra synliga fönster överst på skärmen. De som ligger dockade i fältet intill systemfältet hoppas över.</param>
    /// <returns>Knappens övre vänstra hörn i fysiska pixlar.</returns>
    public static (double X, double Y) Compute(PxRect screen, PxRect work, PxRect? tray, double dpiScale, (int X, int Y)? custom,
        IReadOnlyList<PxRect>? docked = null)
    {
        var w = Width * dpiScale;
        var h = Height * dpiScale;

        if (custom is { } c)   // sparad plats, men alltid kvar på skärmen
        {
            return (Math.Clamp(screen.Left + c.X, screen.Left, screen.Right - w),
                    Math.Clamp(screen.Top + c.Y, screen.Top, screen.Bottom - h));
        }

        var taskbar = screen.Bottom - work.Bottom;   // > 0 när aktivitetsfältet ligger nere
        if (taskbar <= 0)
            return (screen.Right - FallbackFromRight * dpiScale - w, screen.Bottom - h - EdgeGap * dpiScale);

        var y = work.Bottom + (taskbar - h) / 2;
        if (tray is { } t && screen.Contains(t) && t.Top >= work.Bottom)
        {
            var left = SkipDocked(t.Left, screen, work, docked, dpiScale);
            return (left - w - TrayGap * dpiScale, t.Top + (t.Height - h) / 2);
        }

        return (screen.Right - FallbackFromRight * dpiScale - w, y);
    }

    /// <summary>
    /// Andra program kan docka egna fönster i aktivitetsfältet intill systemfältet (som ResourceMonitor).
    /// Flyttar vänsterkanten förbi alla sådana fönster som ligger i en obruten rad från systemfältet.
    /// </summary>
    static int SkipDocked(int left, PxRect screen, PxRect work, IReadOnlyList<PxRect>? docked, double dpiScale)
    {
        if (docked is null) return left;
        var band = new PxRect(screen.Left, work.Bottom, screen.Right, screen.Bottom);
        var adjacent = AdjacentGap * dpiScale;
        var candidates = docked.Where(d => band.Contains(d) && d.Width > 0 && d.Width < screen.Width / 2).ToList();

        for (var moved = true; moved;)
        {
            moved = false;
            foreach (var d in candidates)
            {
                if (d.Left < left && d.Right >= left - adjacent)
                {
                    left = d.Left;
                    moved = true;
                }
            }
        }
        return left;
    }
}
