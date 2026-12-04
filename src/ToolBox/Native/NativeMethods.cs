using System.Runtime.InteropServices;

namespace ToolBox.Native;

internal static class NativeMethods
{
    public const int WM_HOTKEY = 0x0312;
    public const uint MOD_ALT = 0x1, MOD_CONTROL = 0x2, MOD_SHIFT = 0x4, MOD_WIN = 0x8, MOD_NOREPEAT = 0x4000;

    const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;

    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT { public int X, Y; }

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool SetProcessWorkingSetSizeEx(IntPtr process, nuint min, nuint max, uint flags);
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
    const uint QUOTA_LIMITS_HARDWS_MIN_ENABLE = 0x1, QUOTA_LIMITS_HARDWS_MAX_DISABLE = 0x8;

    /// <summary>
    /// Ber Windows att alltid låta minst så här mycket av programmets minne ligga kvar i RAM, så att det inte
    /// flyttas ut till växlingsfilen när panelen inte använts på ett tag. Falskt om Windows sa nej.
    /// </summary>
    public static bool KeepInMemory(long bytes) =>
        SetProcessWorkingSetSizeEx(GetCurrentProcess(), (nuint)bytes, (nuint)(bytes * 2),
            QUOTA_LIMITS_HARDWS_MIN_ENABLE | QUOTA_LIMITS_HARDWS_MAX_DISABLE);

    /// <summary>Windows 11: rundade hörn och mörk titelram. Tyst no-op på äldre Windows.</summary>
    public static void RoundCorners(IntPtr hwnd)
    {
        int dark = 1, round = 2;
        DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, 4);
        DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref round, 4);
    }

    const int GWL_EXSTYLE = -20;
    const int WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x8000000;
    static readonly IntPtr HWND_TOPMOST = new(-1);
    const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOACTIVATE = 0x10;

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetWindowLong(IntPtr hWnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] static extern int SetWindowLong(IntPtr hWnd, int index, int value);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    /// <summary>Fönstret tar aldrig fokus och syns inte i Alt+Tab. Används av knappen vid aktivitetsfältet.</summary>
    public static void MakeNonActivating(IntPtr hwnd) =>
        SetWindowLong(hwnd, GWL_EXSTYLE, GetWindowLong(hwnd, GWL_EXSTYLE) | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);

    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hWnd, uint cmd);
    const uint GW_HWNDPREV = 3;
    const uint SWP_NOOWNERZORDER = 0x200;

    /// <summary>Ligger aktivitetsfältet ovanför fönstret i z-ordningen? Då är knappen dold bakom det.</summary>
    public static bool TaskbarAbove(IntPtr hwnd)
    {
        var taskbar = FindWindow("Shell_TrayWnd", null);
        if (taskbar == IntPtr.Zero) return false;
        var guard = 0;
        for (var w = GetWindow(hwnd, GW_HWNDPREV); w != IntPtr.Zero && guard < 4096; w = GetWindow(w, GW_HWNDPREV), guard++)
            if (w == taskbar) return true;
        return false;
    }

    /// <summary>Lägger fönstret överst bland fönstren som alltid ligger överst, utan att ta fokus.</summary>
    public static void RaiseTopmost(IntPtr hwnd) =>
        SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);

    public delegate void WinEventProc(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint tid, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
    const uint EVENT_SYSTEM_FOREGROUND = 0x3, EVENT_SYSTEM_MENUPOPUPEND = 0x7, EVENT_OBJECT_REORDER = 0x8004, WINEVENT_OUTOFCONTEXT = 0;

    /// <summary>
    /// Meddelar när z-ordningen kan ha ändrats: ett annat fönster blir aktivt, fönster byter ordning (till exempel när
    /// aktivitetsfältet lyfter sig själv) eller en meny stängs. Samma mönster som ResourceMonitor. Kostar inget mellan händelserna.
    /// </summary>
    public static IntPtr[] HookZOrder(WinEventProc proc) => new[]
    {
        SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, proc, 0, 0, WINEVENT_OUTOFCONTEXT),
        SetWinEventHook(EVENT_OBJECT_REORDER, EVENT_OBJECT_REORDER, IntPtr.Zero, proc, 0, 0, WINEVENT_OUTOFCONTEXT),
        SetWinEventHook(EVENT_SYSTEM_MENUPOPUPEND, EVENT_SYSTEM_MENUPOPUPEND, IntPtr.Zero, proc, 0, 0, WINEVENT_OUTOFCONTEXT),
    };

    public static void Unhook(IntPtr[] hooks)
    {
        foreach (var h in hooks) if (h != IntPtr.Zero) UnhookWinEvent(h);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string? className, string? windowName);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string? className, string? windowName);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

    [StructLayout(LayoutKind.Sequential)]
    struct RECT { public int Left, Top, Right, Bottom; }

    delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc proc, IntPtr lParam);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out int value, int size);
    const int DWMWA_CLOAKED = 14;

    /// <summary>
    /// Synliga fönster från andra program, i fysiska pixlar. Används för att hitta fönster som är dockade i
    /// aktivitetsfältet (som ResourceMonitor), så att knappen inte läggs ovanpå dem. Både fönster på toppnivå och
    /// fönster som bäddat in sig i aktivitetsfältet räknas. ToolBox egna fönster och Utforskarens delar av fältet räknas inte.
    /// </summary>
    public static List<Services.PxRect> OtherVisibleWindows()
    {
        var me = (uint)Environment.ProcessId;
        var result = TopLevelWindows(me);
        var taskbar = FindWindow("Shell_TrayWnd", null);
        if (taskbar != IntPtr.Zero)
        {
            GetWindowThreadProcessId(taskbar, out var explorer);
            result.AddRange(VisibleChildren(taskbar, me, explorer));
        }
        return result;
    }

    static List<Services.PxRect> TopLevelWindows(uint me)
    {
        var result = new List<Services.PxRect>();
        EnumWindows((h, _) =>
        {
            if (!IsWindowVisible(h)) return true;
            GetWindowThreadProcessId(h, out var pid);
            if (pid == me) return true;
            if (DwmGetWindowAttribute(h, DWMWA_CLOAKED, out var cloaked, 4) == 0 && cloaked != 0) return true;
            if (GetWindowRect(h, out var r) && r.Right > r.Left && r.Bottom > r.Top)
                result.Add(new Services.PxRect(r.Left, r.Top, r.Right, r.Bottom));
            return true;
        }, IntPtr.Zero);
        return result;
    }

    delegate bool EnumChildProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent, EnumChildProc proc, IntPtr lParam);

    /// <summary>
    /// Synliga barnfönster i <paramref name="parent"/>, i fysiska skärmpixlar, utom de som tillhör processerna i
    /// <paramref name="excludePids"/>. Används för att hitta program som bäddat in sig i aktivitetsfältet (som ResourceMonitor).
    /// Utan förälder blir listan tom, eftersom EnumChildWindows annars räknar upp alla fönster på skärmen.
    /// </summary>
    public static List<Services.PxRect> VisibleChildren(IntPtr parent, params uint[] excludePids)
    {
        var result = new List<Services.PxRect>();
        if (parent == IntPtr.Zero) return result;
        EnumChildWindows(parent, (h, _) =>
        {
            if (!IsWindowVisible(h)) return true;
            GetWindowThreadProcessId(h, out var pid);
            if (Array.IndexOf(excludePids, pid) >= 0) return true;
            if (GetWindowRect(h, out var r) && r.Right > r.Left && r.Bottom > r.Top)
                result.Add(new Services.PxRect(r.Left, r.Top, r.Right, r.Bottom));
            return true;
        }, IntPtr.Zero);
        return result;
    }

    /// <summary>
    /// Finns <paramref name="child"/> bland föräldrarnas barnfönster när de räknas upp? När Sök eller Start är öppen
    /// döljer Windows aktivitetsfältets barnfönster för vanliga program, och då saknas även ToolBox egen knapp.
    /// </summary>
    public static bool IsEnumeratedChild(IntPtr parent, IntPtr child)
    {
        if (parent == IntPtr.Zero || child == IntPtr.Zero) return false;
        var found = false;
        EnumChildWindows(parent, (h, _) =>
        {
            if (h != child) return true;
            found = true;
            return false;
        }, IntPtr.Zero);
        return found;
    }

    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(POINT pt, uint flags);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint dpiX, out uint dpiY);
    const uint MONITOR_DEFAULTTONEAREST = 2;
    const int MDT_EFFECTIVE_DPI = 0;

    /// <summary>Skalningen för skärmen vid punkten (fysiska pixlar): 1.0 vid 100 %, 1.5 vid 150 %.</summary>
    public static double ScaleAt(int x, int y)
    {
        var monitor = MonitorFromPoint(new POINT { X = x, Y = y }, MONITOR_DEFAULTTONEAREST);
        return monitor != IntPtr.Zero && GetDpiForMonitor(monitor, MDT_EFFECTIVE_DPI, out var dpi, out _) == 0 && dpi > 0
            ? dpi / 96.0
            : 1.0;
    }

    /// <summary>Flyttar ett fönster till (x, y) i fysiska skärmpixlar utan att ändra storlek, ordning eller fokus.</summary>
    public static void MoveTo(IntPtr hwnd, int x, int y) =>
        SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE | 0x4 /* SWP_NOZORDER */);

    // ---------- Experiment: knappen inbäddad i aktivitetsfältet ----------

    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetParent(IntPtr child, IntPtr parent);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string name);
    const int GWL_STYLE = -16;
    const int WS_CHILD = 0x40000000, WS_POPUP = unchecked((int)0x80000000), WS_EX_TOPMOST = 0x8;
    const uint GA_PARENT = 1;

    /// <summary>Meddelandet Utforskaren skickar till alla fönster när aktivitetsfältet har skapats på nytt, t.ex. efter en omstart av Utforskaren.</summary>
    public static readonly int TaskbarCreatedMessage = (int)RegisterWindowMessage("TaskbarCreated");

    public static IntPtr Taskbar() => FindWindow("Shell_TrayWnd", null);

    /// <summary>
    /// Gör fönstret till ett barnfönster i aktivitetsfältet. Då följer det med fältet in i det lager (band) Windows
    /// flyttar fältet till när Sök eller Start är öppet, och försvinner aldrig bakom det. Falskt om det inte gick.
    /// </summary>
    public static bool EmbedInTaskbar(IntPtr hwnd, IntPtr taskbar)
    {
        if (taskbar == IntPtr.Zero) return false;
        SetWindowLong(hwnd, GWL_STYLE, (GetWindowLong(hwnd, GWL_STYLE) & ~WS_POPUP) | WS_CHILD);
        SetWindowLong(hwnd, GWL_EXSTYLE, GetWindowLong(hwnd, GWL_EXSTYLE) & ~WS_EX_TOPMOST);
        SetParent(hwnd, taskbar);
        if (GetAncestor(hwnd, GA_PARENT) == taskbar) return true;
        RestorePopupStyle(hwnd);
        return false;
    }

    [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW")]
    static extern IntPtr SendMessageTimeout(IntPtr hwnd, uint message, UIntPtr wParam, IntPtr lParam,
        uint flags, uint milliseconds, out UIntPtr result);

    // Probe from a thread independent of the two queues linked by SetParent.
    public static bool Responds(IntPtr hwnd) => hwnd != IntPtr.Zero
        && SendMessageTimeout(hwnd, 0 /* WM_NULL */, UIntPtr.Zero, IntPtr.Zero,
            0x0002 /* SMTO_ABORTIFHUNG */ | 0x0020 /* SMTO_ERRORONEXIT */, 500, out _) != IntPtr.Zero;

    public static bool DetachFromTaskbar(IntPtr hwnd)
    {
        SetParent(hwnd, IntPtr.Zero);
        if (GetAncestor(hwnd, GA_PARENT) != GetDesktopWindow()) return false;
        RestorePopupStyle(hwnd);
        return true;
    }

    [DllImport("user32.dll")] static extern IntPtr GetDesktopWindow();

    static void RestorePopupStyle(IntPtr hwnd)
    {
        SetWindowLong(hwnd, GWL_STYLE, (GetWindowLong(hwnd, GWL_STYLE) & ~WS_CHILD) | WS_POPUP);
        SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0,
            SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | 0x20 /* SWP_FRAMECHANGED */);
    }

    public static Services.PxRect? WindowRect(IntPtr hwnd) =>
        hwnd != IntPtr.Zero && GetWindowRect(hwnd, out var r) ? new Services.PxRect(r.Left, r.Top, r.Right, r.Bottom) : null;

    /// <summary>Flyttar ett barnfönster (koordinater relativt föräldern, fysiska pixlar) och lägger det överst bland syskonen.</summary>
    public static void MoveChild(IntPtr hwnd, int x, int y, int width, int height) =>
        SetWindowPos(hwnd, IntPtr.Zero /* HWND_TOP */, x, y, width, height, SWP_NOACTIVATE);

    /// <summary>Ligger ett syskonfönster i aktivitetsfältet ovanför barnfönstret? Då läggs det överst igen.</summary>
    public static void RaiseChildIfCovered(IntPtr hwnd)
    {
        if (GetWindow(hwnd, GW_HWNDPREV) != IntPtr.Zero)
            SetWindowPos(hwnd, IntPtr.Zero /* HWND_TOP */, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }

    /// <summary>Systemfältet (klocka, ljud med mera) i det primära aktivitetsfältet, i fysiska pixlar. Null om det inte finns.</summary>
    public static Services.PxRect? TrayRect()
    {
        var taskbar = FindWindow("Shell_TrayWnd", null);
        if (taskbar == IntPtr.Zero) return null;
        var tray = FindWindowEx(taskbar, IntPtr.Zero, "TrayNotifyWnd", null);
        if (tray == IntPtr.Zero || !GetWindowRect(tray, out var r) || r.Right <= r.Left || r.Bottom <= r.Top) return null;
        return new Services.PxRect(r.Left, r.Top, r.Right, r.Bottom);
    }

    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool attach);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();

    /// <summary>Windows låter inte alltid en bakgrundsapp ta fokus (t.ex. när panelen öppnas av en knapp som inte själv tar fokus).</summary>
    public static void ForceForeground(IntPtr hwnd)
    {
        var fg = GetForegroundWindow();
        var fgThread = fg == IntPtr.Zero ? 0 : GetWindowThreadProcessId(fg, out _);
        var me = GetCurrentThreadId();
        if (fgThread != 0 && fgThread != me)
        {
            AttachThreadInput(me, fgThread, true);
            SetForegroundWindow(hwnd);
            AttachThreadInput(me, fgThread, false);
        }
        else SetForegroundWindow(hwnd);
    }
}
