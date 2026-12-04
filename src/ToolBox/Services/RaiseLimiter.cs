namespace ToolBox.Services;

/// <summary>
/// Spärr mot pingpong: knappen får lyfta sig överst högst åtta gånger per sekund, så att den aldrig
/// slåss i oändlighet med ett annat fönster som också envisas med att ligga överst.
/// </summary>
public sealed class RaiseLimiter
{
    const int MaxPerWindow = 8;
    const long WindowMs = 1000;

    long _windowStart = long.MinValue;
    int _count;

    public bool TryAcquire(long nowMs)
    {
        if (_windowStart == long.MinValue || nowMs - _windowStart > WindowMs)
        {
            _windowStart = nowMs;
            _count = 0;
        }
        return ++_count <= MaxPerWindow;
    }
}
