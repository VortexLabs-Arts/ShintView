using System.Text.Json.Nodes;

namespace ShintView.Core.Assistant;

internal static class Json
{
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
