using System.Collections;
using System.Globalization;
using System.Resources;
using System.Windows;

namespace ToolBox.Services;

internal static class UiText
{
    internal static readonly ResourceManager Resources = new("ToolBox.Resources.Strings", typeof(UiText).Assembly);
    static readonly CultureInfo WindowsLanguage = CultureInfo.CurrentUICulture;
    static CultureInfo? _language;

    internal static CultureInfo Resolve(string? preference, CultureInfo windows) =>
        CultureInfo.GetCultureInfo(preference switch
        {
            "sv" => "sv",
            "en" => "en",
            _ => windows.TwoLetterISOLanguageName == "sv" ? "sv" : "en",
        });

    public static bool Apply(string? preference)
    {
        var language = Resolve(preference, WindowsLanguage);
        if (_language?.Name == language.Name) return false;
        _language = language;
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentUICulture = language;
        var defaults = Resources.GetResourceSet(CultureInfo.InvariantCulture, true, false)!;
        foreach (DictionaryEntry item in defaults)
            Application.Current.Resources["Text." + item.Key] = Get((string)item.Key);
        return true;
    }

    public static string Get(string key) =>
        Resources.GetString(key, _language ?? CultureInfo.CurrentUICulture) ?? throw new MissingManifestResourceException(key);

    public static string Format(string key, params object?[] values) =>
        string.Format(CultureInfo.CurrentCulture, Get(key), values);
}
