using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ShintView.Core.Widgets;

public static class DesignFile
{
    public const string Extension = "shintwidget";
    public const int LargestFile = 24 << 20;
    private const int Version = 1;
    private const int MostTokens = 5000;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        IgnoreReadOnlyProperties = true,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    public static byte[] Write(WidgetStyle style) => JsonSerializer.SerializeToUtf8Bytes(new Content(Version, style), Options);

    public static WidgetStyle? Read(byte[] file)
    {
        try
        {
            return file.Length <= LargestFile
                && IsShort(file)
                && JsonSerializer.Deserialize<Content>(file, Options) is { Version: Version, Widget: { Model: WidgetModel.Created, IsValid: true } style }
                    ? style
                    : null;
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    private static bool IsShort(byte[] file)
    {
        var reader = new Utf8JsonReader(file);
        var count = 0;
        while (reader.Read())
        {
            if (++count > MostTokens)
            {
                return false;
            }
        }

        return true;
    }

    private sealed record Content(int Version, WidgetStyle? Widget);
}
