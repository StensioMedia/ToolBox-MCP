using System.Text.Json;
using System.Text.Json.Serialization;
using ToolBox.Models;

namespace ToolBox.Services;

public sealed record LoadResult(ToolBoxConfig Config, string? Error);

/// <summary>Gemensamt JSON-format för ToolBox och katalogläsaren.</summary>
public static class ConfigFormat
{
    static readonly System.Resources.ResourceManager Messages = new("ToolBox.Core.Resources.Strings", typeof(ConfigFormat).Assembly);

    static string Message(string key, params object?[] values) =>
        string.Format(Messages.GetString(key)!, values);

    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Kastar aldrig: allt som går fel blir ett felmeddelande.</summary>
    public static LoadResult Parse(string text)
    {
        try
        {
            var config = JsonSerializer.Deserialize<ToolBoxConfig>(text, Json) ?? new ToolBoxConfig();
            Normalize(config);
            foreach (var s in config.Scripts)
            {
                if (string.IsNullOrWhiteSpace(s.Name)) return new(new ToolBoxConfig(), Message("MissingName"));
                if (string.IsNullOrWhiteSpace(s.Path)) return new(new ToolBoxConfig(), Message("MissingPath", s.Name));
            }
            return new(config, null);
        }
        catch (JsonException e)
        {
            return new(new ToolBoxConfig(), Message("InvalidJson", e.Message));
        }
        catch (Exception e)
        {
            return new(new ToolBoxConfig(), Message("ParseFailure", e.Message));
        }
    }

    /// <summary>JSON kan innehålla null där modellen förväntar sig värden. Ersätt med standardvärden.</summary>
    static void Normalize(ToolBoxConfig config)
    {
        var defaults = new Settings();
        config.Settings ??= new Settings();
        var st = config.Settings;
        if (string.IsNullOrWhiteSpace(st.Hotkey)) st.Hotkey = defaults.Hotkey;
        st.Accent ??= defaults.Accent;
        st.Animation ??= defaults.Animation;

        config.Scripts ??= new();
        config.Scripts.RemoveAll(static entry => entry is null);
        foreach (var s in config.Scripts)
        {
            s.Name ??= "";
            s.Path ??= "";
            s.Arguments ??= "";
            s.WorkingDirectory ??= "";
            s.Icon ??= "";
            if (string.IsNullOrWhiteSpace(s.Category)) s.Category = "Allmänt";
        }
    }
}
