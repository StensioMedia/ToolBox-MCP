namespace ToolBox.Services;

/// <summary>Panelens vänsterkant, överkant och höjd i WPF-enheter (1/96 tum) för skärmen den öppnas på.</summary>
public readonly record struct PanelRect(double Left, double Top, double Height);

/// <summary>
/// Var panelen ska ligga: i nedre vänstra hörnet av arbetsytan, med marginal, aldrig högre än arbetsytan.
/// Arbetsytan anges i fysiska pixlar och räknas om med <b>målskärmens</b> skalning. Med flera skärmar med olika
/// skalning blev panelen annars förskjuten och fel hög första gången den öppnades på en ny skärm.
/// </summary>
public static class PanelPlacement
{
    /// <param name="workArea">Målskärmens arbetsyta i fysiska pixlar.</param>
    /// <param name="scale">Målskärmens skalning: 1.0 vid 100 %, 1.5 vid 150 %.</param>
    /// <param name="desiredHeight">Önskad höjd i WPF-enheter.</param>
    /// <param name="gap">Marginal till arbetsytans kant i WPF-enheter.</param>
    public static PanelRect Compute(PxRect workArea, double scale, double desiredHeight, double gap)
    {
        var height = Math.Min(desiredHeight, workArea.Height / scale - 2 * gap);
        return new PanelRect(
            Left: workArea.Left / scale + gap,
            Top: workArea.Bottom / scale - height - gap,
            Height: height);
    }
}
