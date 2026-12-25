using System.Text.Json;
using System.Text.Json.Serialization;

namespace ShintView.Core.Widgets;

public static class DesignFile
{
    public const string Extension = "shintwidget";
    public const int LargestFile = 16 << 20;
    private const int Version = 1;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        IgnoreReadOnlyProperties = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    public static string Write(WidgetStyle style) => JsonSerializer.Serialize(new Content(Version, style), Options);

    public static async Task<string?> ReadTextAsync(Stream file)
    {
        var letters = new char[LargestFile + 1];
        using var reader = new StreamReader(file);
        var count = await reader.ReadBlockAsync(letters);
        return count > LargestFile ? null : new string(letters, 0, count);
    }

    public static WidgetStyle? Read(string text)
    {
        if (text.Length > LargestFile)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<Content>(text, Options) is { Version: Version, Widget: { IsValid: true, Design: not null } style }
                ? style
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record Content(int Version, WidgetStyle? Widget);
}
