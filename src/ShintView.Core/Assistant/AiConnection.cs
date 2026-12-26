using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace ShintView.Core.Assistant;

internal sealed record AiToolCall(string Name, JsonObject Arguments);

internal sealed record AiMessage(JsonObject Raw, AiToolCall? Call, string? Text);

internal sealed record AiFound(SoftwareState State, IReadOnlyList<LocalModel> Models)
{
    public static AiFound Nobody { get; } = new(SoftwareState.Missing, []);
}

internal abstract partial class AiConnection(LocalServer server) : IDisposable
{
    protected const int ShortMemory = 120;
    private const double WeightInMemory = 1.15;
    private const long MemoryForAnswers = 700L << 20;

    protected static readonly TimeSpan SearchTime = TimeSpan.FromSeconds(4);

    protected LocalServer Server { get; } = server;

    public Uri Address => Server.Address;

    public abstract Task<AiFound> FindAsync(CancellationToken cancellation);

    public abstract Task<bool> IsLocalAsync(LocalModel model, CancellationToken cancellation);

    public abstract Task<AiMessage?> ChatAsync(LocalModel model, JsonArray messages, JsonArray functions, TimeSpan patience, CancellationToken cancellation);

    public abstract JsonObject ResultOf(AiMessage call, string text);

    public abstract Task ReleaseAsync(LocalModel model, CancellationToken cancellation);

    public abstract Task<Services.AiInstall> InstallAsync(string id, IProgress<double> progress, CancellationToken cancellation);

    public void Dispose() => Server.Dispose();

    protected static long MemoryFor(long size) => (long)(size * WeightInMemory) + MemoryForAnswers;

    protected static string ReadableName(string id)
    {
        var name = id[(id.LastIndexOf('/') + 1)..];
        name = name.EndsWith(":latest", StringComparison.Ordinal) ? name[..^7] : name;
        var words = name.Split(['-', ':', '_'], StringSplitOptions.RemoveEmptyEntries)
            .Select(word => Weight().IsMatch(word) ? word.ToUpperInvariant() : $"{char.ToUpperInvariant(word[0])}{word[1..]}");
        return SubjectNumbers.Clean(string.Join(' ', words)) is { Length: > 0 } readable ? readable : "?";
    }

    protected static AiMessage? ReadMessage(JsonNode? message)
    {
        if (message is not JsonObject raw)
        {
            return null;
        }

        var function = raw.List("tool_calls").FirstOrDefault().At("function");
        var arguments = function.At("arguments") switch
        {
            JsonObject value => value,
            JsonValue value when value.TryGetValue<string>(out var text) => ReadArguments(text),
            _ => null,
        };
        var call = function.Text("name") is { } name && arguments is not null ? new AiToolCall(name, arguments) : null;
        return function is not null && call is null ? null : new AiMessage((JsonObject)raw.DeepClone(), call, raw.Text("content"));
    }

    private static JsonObject? ReadArguments(string text)
    {
        try
        {
            return string.IsNullOrWhiteSpace(text) ? [] : JsonNode.Parse(text) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    [GeneratedRegex(@"^\d+(\.\d+)?b$", RegexOptions.IgnoreCase)]
    private static partial Regex Weight();
}
