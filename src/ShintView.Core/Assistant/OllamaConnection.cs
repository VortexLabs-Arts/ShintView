using System.Text.Json.Nodes;
using ShintView.Core.Services;

namespace ShintView.Core.Assistant;

internal sealed class OllamaConnection(LocalServer server) : AiConnection(server)
{
    private const int MostModels = 60;
    private const int Context = 4096;
    private const int LongestAnswer = 160;
    private static readonly TimeSpan DownloadSilence = TimeSpan.FromMinutes(2);

    public override async Task<AiFound> FindAsync(CancellationToken cancellation)
    {
        if ((await Server.ReadAsync("/api/version", null, SearchTime, cancellation).ConfigureAwait(false)).Text("version") is null)
        {
            return AiFound.Nobody;
        }

        var tags = Server.ReadAsync("/api/tags", null, SearchTime, cancellation);
        var loaded = (await Server.ReadAsync("/api/ps", null, SearchTime, cancellation).ConfigureAwait(false)).List("models")
            .Select(model => model.Text("name")).ToHashSet();
        var models = (await tags.ConfigureAwait(false)).List("models").Take(MostModels).Where(model => model.Text("name") is { Length: > 0 });
        return new AiFound(SoftwareState.Running, await Task.WhenAll(models.Select(async model =>
        {
            var id = model.Text("name")!;
            var card = await ShowAsync(id, cancellation).ConfigureAwait(false);
            var size = model.Whole("size");
            return new LocalModel(id, ReadableName(id), AiSoftware.Ollama, size, MemoryFor(size))
            {
                IsLoaded = loaded.Contains(id),
                CanThink = card.Has("capabilities", "thinking"),
                Problem = ProblemOf(id, size, model, card),
            };
        })).ConfigureAwait(false));
    }

    public override async Task<bool> IsLocalAsync(LocalModel model, CancellationToken cancellation) =>
        ProblemOf(model.Id, model.Size, null, await ShowAsync(model.Id, cancellation).ConfigureAwait(false)) == AiProblem.None;

    public override async Task<AiMessage?> ChatAsync(
        LocalModel model, JsonArray messages, JsonArray functions, TimeSpan patience, CancellationToken cancellation)
    {
        var body = new JsonObject
        {
            ["model"] = model.Id,
            ["messages"] = messages.DeepClone(),
            ["tools"] = functions.DeepClone(),
            ["stream"] = false,
            ["keep_alive"] = ShortMemory,
            ["options"] = new JsonObject { ["temperature"] = 0, ["num_ctx"] = Context, ["num_predict"] = LongestAnswer },
        };
        if (model.CanThink)
        {
            body["think"] = false;
        }

        var answer = await Server.ReadAsync("/api/chat", body, patience, cancellation).ConfigureAwait(false);
        return answer.Text("remote_host") is { Length: > 0 } || answer.Text("remote_model") is { Length: > 0 } ? null : ReadMessage(answer.At("message"));
    }

    public override JsonObject ResultOf(AiMessage call, string text) =>
        new() { ["role"] = "tool", ["tool_name"] = call.Call?.Name, ["content"] = text };

    public override Task ReleaseAsync(LocalModel model, CancellationToken cancellation) =>
        Server.SendAsync("/api/generate", new JsonObject { ["model"] = model.Id, ["keep_alive"] = 0 }, SearchTime, cancellation);

    public override async Task<AiInstall> InstallAsync(string id, long size, IProgress<double> progress, CancellationToken cancellation)
    {
        var parts = new Dictionary<string, (long Done, long Total)>();
        try
        {
            await foreach (var line in Server.FollowAsync("/api/pull", new JsonObject { ["model"] = id, ["stream"] = true }, DownloadSilence, cancellation).ConfigureAwait(false))
            {
                if (line.Text("error") is { } error)
                {
                    return error.Contains("space", StringComparison.OrdinalIgnoreCase) ? AiInstall.NoSpace : AiInstall.Cut;
                }

                if (line.Text("status") == "success")
                {
                    return AiInstall.Done;
                }

                if (line.Text("digest") is { } part && line.Whole("total") is > 0 and var total)
                {
                    parts[part] = (Math.Clamp(line.Whole("completed"), 0, total), total);
                    progress.Report(100.0 * parts.Values.Sum(one => one.Done) / Math.Max(size, parts.Values.Sum(one => one.Total)));
                }
            }
        }
        catch (Exception error) when (LocalServer.IsSilence(error, cancellation))
        {
        }

        return AiInstall.Cut;
    }

    private Task<JsonNode?> ShowAsync(string id, CancellationToken cancellation) =>
        Server.ReadAsync("/api/show", new JsonObject { ["model"] = id }, SearchTime, cancellation);

    private static AiProblem ProblemOf(string id, long size, JsonNode? tag, JsonNode? card)
    {
        if (id.Contains("cloud", StringComparison.OrdinalIgnoreCase) || new[] { tag, card }.Any(IsRemote))
        {
            return AiProblem.Online;
        }

        return size <= 0 || card is null || card.At("details").Text("format") is not ("gguf" or "safetensors") ? AiProblem.NotProvenLocal
            : !card.Has("capabilities", "completion") ? AiProblem.NotForText
            : !card.Has("capabilities", "tools") ? AiProblem.NoTools
            : AiProblem.None;
    }

    private static bool IsRemote(JsonNode? node) =>
        node.Text("remote_host") is { Length: > 0 } || node.Text("remote_model") is { Length: > 0 };
}
