using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using ShintView.Core.Alerts;
using ShintView.Core.Languages;
using ShintView.Core.Widgets;

namespace ShintView.Core.Settings;

public sealed record LoadedSettings(AppSettings Settings, bool WasRepaired);

public sealed class SettingsFile(string path)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        IgnoreReadOnlyProperties = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public LoadedSettings Load()
    {
        string text;
        try
        {
            text = File.ReadAllText(path);
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            return new LoadedSettings(new AppSettings(), WasRepaired: false);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return new LoadedSettings(new AppSettings(), WasRepaired: true);
        }

        return Read(text);
    }

    public bool Save(AppSettings settings)
    {
        var temporary = path + ".new";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using (var file = File.Create(temporary))
            {
                JsonSerializer.Serialize(file, settings, Options);
                file.Flush(flushToDisk: true);
            }

            File.Move(temporary, path, overwrite: true);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static LoadedSettings Read(string text)
    {
        JsonObject? root;
        try
        {
            root = JsonNode.Parse(text) as JsonObject;
        }
        catch (JsonException)
        {
            root = null;
        }

        if (root is null)
        {
            return new LoadedSettings(new AppSettings(), WasRepaired: true);
        }

        var reader = new Reader(root);
        var normal = new AppSettings();
        var settings = new AppSettings
        {
            Language = reader.Get("language", normal.Language, value => value is Localizer.English or Localizer.French),
            HasFinishedWelcome = reader.Get("hasFinishedWelcome", normal.HasFinishedWelcome),
            Appearance = reader.Get("appearance", normal.Appearance, Enum.IsDefined),
            StartsWithWindows = reader.Get("startsWithWindows", normal.StartsWithWindows),
            ShowsWidget = reader.Get("showsWidget", normal.ShowsWidget),
            WidgetHiddenUntil = reader.Get("widgetHiddenUntil", normal.WidgetHiddenUntil),
            LooksForUpdates = reader.Get("looksForUpdates", normal.LooksForUpdates),
            Widget = reader.Get("widget", normal.Widget, style => style.IsValid),
            WorkInProgress = reader.Get("workInProgress", normal.WorkInProgress, style => style is { IsValid: true, Design: not null }),
            WidgetPlace = reader.Get("widgetPlace", normal.WidgetPlace, place => place.IsValid),
            SavedStyles = reader.Get(
                "savedStyles", normal.SavedStyles, styles => styles.All(style => style is { IsValid: true })),
            Thresholds = reader.Get("thresholds", normal.Thresholds, MeasureThresholds.AreValid),
            WatchSound = reader.Get("watchSound", normal.WatchSound, Enum.IsDefined),
            HighSound = reader.Get("highSound", normal.HighSound, Enum.IsDefined),
            CriticalSound = reader.Get("criticalSound", normal.CriticalSound, Enum.IsDefined),
            Volume = reader.Get("volume", normal.Volume, value => value is >= 0 and <= 100),
            Quiet = reader.Get("quiet", normal.Quiet, Enum.IsDefined),
            QuietUntil = reader.Get("quietUntil", normal.QuietUntil),
            ChosenAi = reader.Get("chosenAi", normal.ChosenAi, ai => ai is { IsValid: true }),
            PowerSupply = reader.Get("powerSupply", normal.PowerSupply, note => note is { IsValid: true }),
            DiskMapShare = reader.Get("diskMapShare", normal.DiskMapShare, value => value is >= 0.1 and <= 0.9),
            EnlargedDiskPane = reader.Get("enlargedDiskPane", normal.EnlargedDiskPane, Enum.IsDefined),
        };
        return new LoadedSettings(settings, reader.WasRepaired);
    }

    private sealed class Reader(JsonObject root)
    {
        public bool WasRepaired { get; private set; }

        public T Get<T>(string name, T normal, Func<T, bool>? isValid = null)
        {
            if (!root.TryGetPropertyValue(name, out var node) || node is null)
            {
                return normal;
            }

            try
            {
                if (node.Deserialize<T>(Options) is { } value && isValid?.Invoke(value) != false)
                {
                    return value;
                }
            }
            catch (Exception error) when (error is JsonException or InvalidOperationException or FormatException)
            {
            }

            WasRepaired = true;
            return normal;
        }
    }
}
