using ToolBox.Services;

namespace ToolBox.Tests;

/// <summary>
/// Panelens läge räknas med skalningen för skärmen den öppnas på, inte den skärm den låg på senast.
/// Värdena är i WPF-enheter (1/96 tum) för målskärmen.
/// </summary>
public class PanelPlacementTests
{
    const double Gap = 12;

    [Fact]
    public void At_100_percent_the_panel_sits_in_the_bottom_left_corner_of_the_work_area()
    {
        var p = PanelPlacement.Compute(new PxRect(0, 0, 2560, 1392), scale: 1.0, desiredHeight: 740, gap: Gap);
        Assert.Equal(12, p.Left);
        Assert.Equal(740, p.Height);
        Assert.Equal(1392 - 740 - 12, p.Top);
    }

    [Fact]
    public void At_150_percent_pixels_are_converted_with_the_target_screens_scale()
    {
        // 3840x2160 vid 150 % med 72 px aktivitetsfält: arbetsytan är 2560x1392 WPF-enheter.
        var p = PanelPlacement.Compute(new PxRect(0, 0, 3840, 2088), scale: 1.5, desiredHeight: 740, gap: Gap);
        Assert.Equal(12, p.Left);
        Assert.Equal(740, p.Height);
        Assert.Equal(2088 / 1.5 - 740 - 12, p.Top);
    }

    [Fact]
    public void A_screen_to_the_left_of_the_main_screen_keeps_its_negative_position()
    {
        var p = PanelPlacement.Compute(new PxRect(-1920, 357, 0, 1389), scale: 1.0, desiredHeight: 740, gap: Gap);
        Assert.Equal(-1920 + 12, p.Left);
        Assert.Equal(1389 - 740 - 12, p.Top);
    }

    [Fact]
    public void The_panel_is_never_taller_than_the_work_area()
    {
        // 1366x728 arbetsyta vid 125 %: 582 WPF-enheter hög, minus marginal överst och nederst.
        var p = PanelPlacement.Compute(new PxRect(0, 0, 1366, 728), scale: 1.25, desiredHeight: 740, gap: Gap);
        Assert.Equal(728 / 1.25 - 2 * Gap, p.Height, precision: 6);
        Assert.Equal(Gap, p.Top, precision: 6);
    }
}
