using ToolBox.Services;

namespace ToolBox.Tests;

public class ButtonPlacementTests
{
    // Anders skärm: 2560x1440 i 100 %, aktivitetsfältet 48 px högt, systemfältet börjar vid x = 2378.
    static readonly PxRect Screen = new(0, 0, 2560, 1440);
    static readonly PxRect Work = new(0, 0, 2560, 1392);
    static readonly PxRect Tray = new(2378, 1392, 2560, 1440);

    [Fact]
    public void Sits_just_left_of_the_tray_and_centred_in_the_taskbar()
    {
        var (x, y) = ButtonPlacement.Compute(Screen, Work, Tray, dpiScale: 1.0, custom: null);
        Assert.Equal(2378 - 48 - 4, x);
        Assert.Equal(1392 + (48 - 44) / 2, y);
    }

    [Fact]
    public void Scales_size_and_gap_with_dpi()
    {
        var screen = new PxRect(0, 0, 3840, 2160);
        var work = new PxRect(0, 0, 3840, 2088);          // 72 px högt fält vid 150 %
        var tray = new PxRect(3567, 2088, 3840, 2160);
        var (x, y) = ButtonPlacement.Compute(screen, work, tray, dpiScale: 1.5, custom: null);
        Assert.Equal(3567 - 72 - 6, x);
        Assert.Equal(2088 + (72 - 66) / 2, y);
    }

    [Fact]
    public void Without_a_tray_it_goes_to_the_right_part_of_the_taskbar_never_the_start_button()
    {
        var (x, y) = ButtonPlacement.Compute(Screen, Work, tray: null, dpiScale: 1.0, custom: null);
        Assert.Equal(2560 - 200 - 48, x);
        Assert.Equal(1394, y);
    }

    [Fact]
    public void A_tray_outside_this_screen_is_ignored()
    {
        var elsewhere = new PxRect(-500, 300, -300, 348);
        var (x, _) = ButtonPlacement.Compute(Screen, Work, elsewhere, dpiScale: 1.0, custom: null);
        Assert.Equal(2560 - 200 - 48, x);
    }

    [Fact]
    public void Without_a_taskbar_at_the_bottom_it_floats_in_the_bottom_right_corner()
    {
        var (x, y) = ButtonPlacement.Compute(Screen, work: Screen, tray: null, dpiScale: 1.0, custom: null);
        Assert.Equal(2560 - 200 - 48, x);
        Assert.Equal(1440 - 44 - 8, y);
    }

    // ResourceMonitor ligger dockad i fältet mellan x = 1962 och 2370, direkt till vänster om systemfältet.
    static readonly PxRect ResourceMonitor = new(1962, 1392, 2370, 1440);

    [Fact]
    public void Goes_left_of_a_window_docked_next_to_the_tray()
    {
        var (x, y) = ButtonPlacement.Compute(Screen, Work, Tray, 1.0, null, new[] { ResourceMonitor });
        Assert.Equal(1962 - 48 - 4, x);
        Assert.Equal(1394, y);
    }

    [Fact]
    public void Skips_a_chain_of_docked_windows()
    {
        var other = new PxRect(1700, 1392, 1950, 1440);
        var (x, _) = ButtonPlacement.Compute(Screen, Work, Tray, 1.0, null, new[] { other, ResourceMonitor });
        Assert.Equal(1700 - 48 - 4, x);
    }

    [Fact]
    public void Ignores_a_docked_window_that_is_not_next_to_the_tray()
    {
        var farLeft = new PxRect(600, 1392, 900, 1440);
        var (x, _) = ButtonPlacement.Compute(Screen, Work, Tray, 1.0, null, new[] { farLeft });
        Assert.Equal(2378 - 48 - 4, x);
    }

    [Fact]
    public void Ignores_ordinary_windows_above_the_taskbar()
    {
        var app = new PxRect(1000, 100, 2400, 1300);
        var (x, _) = ButtonPlacement.Compute(Screen, Work, Tray, 1.0, null, new[] { app });
        Assert.Equal(2378 - 48 - 4, x);
    }

    [Fact]
    public void Ignores_windows_that_cover_most_of_the_taskbar()
    {
        var wide = new PxRect(0, 1392, 2370, 1440);
        var (x, _) = ButtonPlacement.Compute(Screen, Work, Tray, 1.0, null, new[] { wide });
        Assert.Equal(2378 - 48 - 4, x);
    }

    // ---------- Ctrl+dra längs aktivitetsfältet: läget sparas som avstånd från fältets högra kant ----------

    static readonly PxRect Taskbar = new(0, 1392, 2560, 1440);

    [Fact]
    public void A_saved_offset_from_the_right_edge_places_the_button_in_the_taskbar()
    {
        var (x, y) = ButtonPlacement.ComputeInTaskbar(Taskbar, offsetFromRight: 650, dpiScale: 1.0);
        Assert.Equal(2560 - 650, x);
        Assert.Equal(1392 + (48 - 44) / 2, y);
    }

    [Fact]
    public void The_offset_and_size_follow_dpi()
    {
        var taskbar = new PxRect(0, 2088, 3840, 2160);
        var (x, y) = ButtonPlacement.ComputeInTaskbar(taskbar, offsetFromRight: 900, dpiScale: 1.5);
        Assert.Equal(3840 - 900, x);
        Assert.Equal(2088 + (72 - 66) / 2, y);
    }

    [Fact]
    public void An_offset_past_the_left_edge_is_kept_in_the_taskbar()
    {
        var (x, _) = ButtonPlacement.ComputeInTaskbar(Taskbar, offsetFromRight: 5000, dpiScale: 1.0);
        Assert.Equal(0, x);
    }

    [Fact]
    public void An_offset_past_the_right_edge_is_kept_in_the_taskbar()
    {
        var (x, _) = ButtonPlacement.ComputeInTaskbar(Taskbar, offsetFromRight: 10, dpiScale: 1.0);
        Assert.Equal(2560 - 48, x);
    }

    [Fact]
    public void A_taskbar_narrower_than_the_button_does_not_throw()
    {
        // Mitt i ett byte av skalning anger Windows en kort stund ett aktivitetsfält som är smalare än knappen.
        // Ett undantag här stoppade timern som placerar knappen, så knappen blev kvar längst till vänster.
        var squeezed = new PxRect(0, 1392, 20, 1440);
        var (x, _) = ButtonPlacement.ComputeInTaskbar(squeezed, offsetFromRight: 651, dpiScale: 1.25, docked: [ResourceMonitor]);
        Assert.Equal(0, x);
    }

    // ---------- ett draget läge viker undan för program som dockat sig i fältet (som ResourceMonitor) ----------

    [Fact]
    public void A_dragged_position_on_top_of_a_docked_window_moves_left_of_it()
    {
        var (x, _) = ButtonPlacement.ComputeInTaskbar(Taskbar, offsetFromRight: 500, dpiScale: 1.0, docked: [ResourceMonitor]);
        Assert.Equal(1962 - 48 - 4, x);
    }

    [Fact]
    public void A_dragged_position_squashed_against_a_docked_window_keeps_the_normal_gap()
    {
        var (x, _) = ButtonPlacement.ComputeInTaskbar(Taskbar, offsetFromRight: 648, dpiScale: 1.0, docked: [ResourceMonitor]);
        Assert.Equal(1962 - 48 - 4, x);
    }

    [Fact]
    public void A_dragged_position_just_right_of_a_docked_window_also_moves_left_of_it()
    {
        var (x, _) = ButtonPlacement.ComputeInTaskbar(Taskbar, offsetFromRight: 2560 - 2372, dpiScale: 1.0, docked: [ResourceMonitor]);
        Assert.Equal(1962 - 48 - 4, x);
    }

    [Fact]
    public void A_dragged_position_clear_of_docked_windows_stays_put()
    {
        var (x, _) = ButtonPlacement.ComputeInTaskbar(Taskbar, offsetFromRight: 1000, dpiScale: 1.0, docked: [ResourceMonitor]);
        Assert.Equal(2560 - 1000, x);
    }

    [Fact]
    public void A_dragged_position_skips_a_whole_row_of_docked_windows()
    {
        var other = new PxRect(1700, 1392, 1950, 1440);
        var (x, _) = ButtonPlacement.ComputeInTaskbar(Taskbar, offsetFromRight: 500, dpiScale: 1.0, docked: [ResourceMonitor, other]);
        Assert.Equal(1700 - 48 - 4, x);
    }

    [Fact]
    public void Windows_outside_the_taskbar_do_not_move_a_dragged_position()
    {
        var window = new PxRect(1800, 100, 2300, 900);
        var (x, _) = ButtonPlacement.ComputeInTaskbar(Taskbar, offsetFromRight: 500, dpiScale: 1.0, docked: [window]);
        Assert.Equal(2560 - 500, x);
    }

    [Fact]
    public void The_gap_to_a_docked_window_follows_dpi()
    {
        var taskbar = new PxRect(0, 2088, 3840, 2160);
        var docked = new PxRect(2900, 2088, 3500, 2160);
        var (x, _) = ButtonPlacement.ComputeInTaskbar(taskbar, offsetFromRight: 600, dpiScale: 1.5, docked: [docked]);
        Assert.Equal(2900 - 72 - 6, x);
    }

    [Fact]
    public void The_offset_is_measured_from_the_right_edge_of_the_taskbar()
    {
        Assert.Equal(650, ButtonPlacement.OffsetFromRight(Taskbar, buttonLeft: 1910));
        Assert.Equal(650, ButtonPlacement.OffsetFromRight(new PxRect(-1920, 1032, 640, 1080), buttonLeft: -10));
    }

    [Fact]
    public void A_saved_position_wins_over_the_tray()
    {
        var (x, y) = ButtonPlacement.Compute(Screen, Work, Tray, dpiScale: 1.0, custom: (1921, 1394));
        Assert.Equal(1921, x);
        Assert.Equal(1394, y);
    }

    [Fact]
    public void A_saved_position_is_kept_on_screen()
    {
        var screen = new PxRect(100, 50, 2660, 1490);
        var (x, y) = ButtonPlacement.Compute(screen, screen, null, dpiScale: 1.0, custom: (5000, -20));
        Assert.Equal(2660 - 48, x);
        Assert.Equal(50, y);
    }
}
