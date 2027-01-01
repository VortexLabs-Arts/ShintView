using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ShintView.Core.Assistant;

internal static class Json
{
    private static readonly JsonDocumentOptions Strictly = new() { AllowDuplicateProperties = false };

    // JsonNode reads names and texts later, so a broken one would throw far from here.
    public static JsonNode? Read(ReadOnlySpan<byte> text)
    {
        try
        {
            var reader = new Utf8JsonReader(text);
            while (reader.Read())
            {
                if (reader.TokenType is JsonTokenType.PropertyName or JsonTokenType.String)
                {
                    reader.GetString();
                }
            }

            return JsonNode.Parse(text, documentOptions: Strictly);
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    public static JsonNode? Read(string text) => Read(Encoding.UTF8.GetBytes(text));

    public static JsonNode? At(this JsonNode? node, string name) => node is JsonObject value ? value[name] : null;

    public static string? Text(this JsonNode? node, string name) =>
        node.At(name) is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    public static long Whole(this JsonNode? node, string name) =>
        node.At(name) is JsonValue value && value.TryGetValue<long>(out var number) ? number : 0;

    public static bool IsTrue(this JsonNode? node, string name) =>
        node.At(name) is JsonValue value && value.TryGetValue<bool>(out var isTrue) && isTrue;

    public static IEnumerable<JsonNode?> List(this JsonNode? node, string name) => node.At(name) as JsonArray ?? [];

    public static bool Has(this JsonNode? node, string name, string value) =>
        node.List(name).Any(item => item is JsonValue text && text.TryGetValue<string>(out var written) && written == value);
}
