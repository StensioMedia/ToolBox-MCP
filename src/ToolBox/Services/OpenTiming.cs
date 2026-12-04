using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace ToolBox.Services;

/// <summary>
/// Mäter hur lång tid det tar att öppna panelen och skriver en rad per öppning i open.log: tiden från klicket
/// tills det hanteras, varje steg, sidfel (minne som fick läsas in igen) och processortid.
/// </summary>
public static class OpenTiming
{
    static Stopwatch? _sw;
    static readonly StringBuilder _steps = new();
    static long _faults0, _ws0;
    static TimeSpan _cpu0;
    static int _gc0, _gc2, _inputMs;
    static DateTime? _lastOpen;

    public static bool Running => _sw is not null;

    public static string LogPath => Path.Combine(Path.GetDirectoryName(ConfigStore.DefaultPath)!, "open.log");

    /// <summary>Startar en mätning. inputMs är tiden från klicket eller tangenten tills det hanterades, -1 om okänd.</summary>
    public static void Begin(int inputMs)
    {
        _inputMs = inputMs;
        (_faults0, _ws0) = Memory();
        _cpu0 = Process.GetCurrentProcess().TotalProcessorTime;
        _gc0 = GC.CollectionCount(0);
        _gc2 = GC.CollectionCount(2);
        _steps.Clear();
        _sw = Stopwatch.StartNew();
    }

    public static void Mark(string step)
    {
        if (_sw is null) return;
        _steps.Append($" {step}={_sw.ElapsedMilliseconds}");
    }

    public static void End()
    {
        if (_sw is not { } sw) return;
        _sw = null;
        var total = sw.ElapsedMilliseconds;
        var (faults, ws) = Memory();
        var cpu = (Process.GetCurrentProcess().TotalProcessorTime - _cpu0).TotalMilliseconds;
        var idle = _lastOpen is { } last ? $"{(DateTime.Now - last).TotalMinutes:F0} min" : "första";
        _lastOpen = DateTime.Now;
        var line = $"{DateTime.Now:s} totalt={total} ms klick={_inputMs} ms{_steps} | sedan_förra={idle} sidfel={faults - _faults0} " +
                   $"cpu={cpu:F0} ms gc0={GC.CollectionCount(0) - _gc0} gc2={GC.CollectionCount(2) - _gc2} " +
                   $"minne_före={_ws0 >> 20} MB minne_efter={ws >> 20} MB\n";
        try { File.AppendAllText(LogPath, line); } catch { }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct PROCESS_MEMORY_COUNTERS
    {
        public uint cb, PageFaultCount;
        public nuint PeakWorkingSetSize, WorkingSetSize, QuotaPeakPagedPoolUsage, QuotaPagedPoolUsage,
            QuotaPeakNonPagedPoolUsage, QuotaNonPagedPoolUsage, PagefileUsage, PeakPagefileUsage;
    }

    [DllImport("psapi.dll")] static extern bool GetProcessMemoryInfo(IntPtr process, out PROCESS_MEMORY_COUNTERS c, uint size);
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();

    static (long Faults, long WorkingSet) Memory()
    {
        var size = (uint)Marshal.SizeOf<PROCESS_MEMORY_COUNTERS>();
        return GetProcessMemoryInfo(GetCurrentProcess(), out var c, size) ? (c.PageFaultCount, (long)c.WorkingSetSize) : (0, 0);
    }

    [DllImport("user32.dll")] static extern int GetMessageTime();

    /// <summary>Millisekunder sedan meddelandet som hanteras just nu (klick eller snabbtangent) skapades.</summary>
    public static int SinceCurrentMessage() => unchecked(Environment.TickCount - GetMessageTime());
}
