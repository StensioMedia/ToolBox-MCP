using System.Runtime.InteropServices;
using ToolBox.Native;

namespace ToolBox.Tests;

/// <summary>
/// ResourceMonitor och liknande kan ligga inbäddade som barnfönster i aktivitetsfältet. Testerna skapar en egen
/// förälder med ett barnfönster (utanför skärmen) i stället för att röra det riktiga aktivitetsfältet.
/// </summary>
public sealed class VisibleChildrenTests : IDisposable
{
    const int WS_POPUP = unchecked((int)0x80000000), WS_CHILD = 0x40000000, WS_VISIBLE = 0x10000000;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr CreateWindowEx(int exStyle, string cls, string? name, int style, int x, int y, int w, int h,
        IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
    [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr hwnd);

    readonly IntPtr _parent;

    public VisibleChildrenTests()
    {
        _parent = CreateWindowEx(0, "STATIC", null, WS_POPUP | WS_VISIBLE, -4000, -4000, 300, 48, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        Assert.NotEqual(IntPtr.Zero, _parent);
    }

    public void Dispose() => DestroyWindow(_parent);

    IntPtr Child(int x, int width, bool visible) =>
        CreateWindowEx(0, "STATIC", null, WS_CHILD | (visible ? WS_VISIBLE : 0), x, 4, width, 40, _parent, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);

    [Fact]
    public void Finds_a_visible_child_window_in_screen_pixels()
    {
        Child(x: 120, width: 90, visible: true);
        var r = Assert.Single(NativeMethods.VisibleChildren(_parent));
        Assert.Equal(-4000 + 120, r.Left);
        Assert.Equal(90, r.Width);
        Assert.Equal(40, r.Height);
    }

    [Fact]
    public void Skips_hidden_child_windows()
    {
        Child(x: 10, width: 50, visible: false);
        Assert.Empty(NativeMethods.VisibleChildren(_parent));
    }

    [Fact]
    public void Skips_child_windows_from_excluded_processes()
    {
        Child(x: 10, width: 50, visible: true);
        Assert.Empty(NativeMethods.VisibleChildren(_parent, (uint)Environment.ProcessId));
    }

    [Fact]
    public void No_parent_gives_no_windows()
    {
        Assert.Empty(NativeMethods.VisibleChildren(IntPtr.Zero));
    }

    // När Sök är öppen döljer Windows aktivitetsfältets barnfönster för uppräkningen. Knappen märker det på att
    // den inte hittar sig själv, och flyttar sig då inte.
    [Fact]
    public void A_child_window_is_found_among_its_parents_children()
    {
        var child = Child(x: 10, width: 50, visible: true);
        Assert.True(NativeMethods.IsEnumeratedChild(_parent, child));
    }

    [Fact]
    public void A_window_that_is_not_a_child_is_not_found()
    {
        var other = CreateWindowEx(0, "STATIC", null, WS_POPUP, -4000, -3000, 50, 50, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        try { Assert.False(NativeMethods.IsEnumeratedChild(_parent, other)); }
        finally { DestroyWindow(other); }
    }

    [Fact]
    public void Nothing_is_found_without_a_parent()
    {
        var child = Child(x: 10, width: 50, visible: true);
        Assert.False(NativeMethods.IsEnumeratedChild(IntPtr.Zero, child));
    }
}
