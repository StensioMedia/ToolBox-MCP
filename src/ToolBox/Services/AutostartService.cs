using Microsoft.Win32;

namespace ToolBox.Services;

public static class AutostartService
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ValueName = "ToolBox";

    public static void Set(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            if (key is null) return;
            var exe = Environment.ProcessPath;
            if (enabled && exe is not null)
            {
                var wanted = "\"" + exe + "\"";
                if (key.GetValue(ValueName) as string != wanted) key.SetValue(ValueName, wanted);
            }
            else if (key.GetValue(ValueName) is not null) key.DeleteValue(ValueName, false);
        }
        catch { /* autostart är en bekvämlighet, aldrig ett krav */ }
    }
}
