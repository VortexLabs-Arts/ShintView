using System.Net;
using System.Text.Json.Nodes;
using ShintView.Core.Programs;
using ShintView.Core.Services;

namespace ShintView.Core.Assistant;

internal class OpenAiConnection(LocalServer server, IAiPlaces places) : AiConnection(server)
{
    private const int LongestAnswer = 300;

    protected IAiPlaces Places { get; } = places;

    public override async Task<AiFound> FindAsync(CancellationToken cancellation)
    {
        var ids = (await Server.ReadAsync("/v1/models", null, SearchTime, cancellation).ConfigureAwait(false))
            .List("data").Select(model => model.Text("id")).OfType<string>().Where(id => id.Length > 0).ToArray();
        if (ids.Length == 0)
        {
            return AiFound.Nobody;
        }

        var size = await LocalSizeAsync(cancellation).ConfigureAwait(false);
        return new AiFound(SoftwareState.Running, [.. ids.Select(id => new LocalModel(id, ReadableName(id), AiSoftware.Other, size, MemoryFor(size))
        {
            Address = Server.Address,
            IsLoaded = true,
            CanThink = true,
            Problem = size > 0 && ids.Length == 1 ? AiProblem.None : AiProblem.NotProvenLocal,
        })]);
    }

    public override async Task<bool> IsLocalAsync(LocalModel model, CancellationToken cancellation) =>
        await LocalSizeAsync(cancellation).ConfigureAwait(false) > 0;

    public override async Task<AiMessage?> ChatAsync(
        LocalModel model, JsonArray messages, JsonArray functions, TimeSpan patience, CancellationToken cancellation)
    {
        var body = new JsonObject
        {
            ["model"] = model.Id,
            ["messages"] = messages.DeepClone(),
            ["tools"] = functions.DeepClone(),
            ["stream"] = false,
            ["temperature"] = 0,
            ["max_tokens"] = LongestAnswer,
            ["ttl"] = ShortMemory,
        };
        if (model.CanThink)
        {
            body["reasoning_effort"] = "none";
            body["chat_template_kwargs"] = new JsonObject { ["enable_thinking"] = false };
        }

        var answer = await Server.ReadAsync("/v1/chat/completions", body, patience, cancellation).ConfigureAwait(false);
        return ReadMessage(answer.List("choices").FirstOrDefault().At("message"));
    }

    public override JsonObject ResultOf(AiMessage call, string text) => new()
    {
        ["role"] = "tool",
        ["tool_call_id"] = call.Raw.List("tool_calls").FirstOrDefault().Text("id") ?? "",
        ["content"] = text,
    };

    public override Task ReleaseAsync(LocalModel model, CancellationToken cancellation) => Task.CompletedTask;

    public override Task<AiInstall> InstallAsync(string id, long size, IProgress<double> progress, CancellationToken cancellation) =>
        Task.FromResult(AiInstall.Cut);

    // Only llama.cpp says which file it reads. Without that file on this PC, nothing proves that the answers are made here.
    private async Task<long> LocalSizeAsync(CancellationToken cancellation) =>
        (await Server.ReadAsync("/props", null, SearchTime, cancellation).ConfigureAwait(false)).Text("model_path") is { } path
            ? Places.SizeOfModelFile(path) ?? 0
            : 0;
}

internal sealed class LmStudioConnection(LocalServer server, IAiPlaces places) : OpenAiConnection(server, places)
{
    private static readonly TimeSpan DownloadPace = TimeSpan.FromSeconds(1);
    private const int MostSilentLooks = 60;

    public override async Task<AiFound> FindAsync(CancellationToken cancellation)
    {
        var answer = await Server.SendAsync("/api/v1/models", null, SearchTime, cancellation).ConfigureAwait(false);
        if (answer?.Status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            return new AiFound(SoftwareState.Locked, []);
        }

        if (answer is not { Status: HttpStatusCode.OK } || answer.Body.At("models") is not JsonArray models)
        {
            return AiFound.Nobody;
        }

        var isAlone = models.Count > 0 && await Places.IsLmStudioAloneAsync(cancellation).ConfigureAwait(false);
        return new AiFound(SoftwareState.Running, [.. models.Where(model => model.Text("key") is { Length: > 0 }).Select(model =>
        {
            var size = model.Whole("size_bytes");
            var name = model.Text("display_name");
            return new LocalModel(
                model.Text("key")!, string.IsNullOrWhiteSpace(name) ? ReadableName(model.Text("key")!) : PlainName.Of(name), AiSoftware.LmStudio, size, MemoryFor(size))
            {
                IsLoaded = model.List("loaded_instances").Any(),
                CanThink = model.At("capabilities").At("reasoning") is not null,
                Problem = model.Text("type") != "llm" ? AiProblem.NotForText
                    : !isAlone || size <= 0 || model.Text("format") is null ? AiProblem.NotProvenLocal
                    : !model.At("capabilities").IsTrue("trained_for_tool_use") ? AiProblem.NoTools
                    : AiProblem.None,
            };
        })]);
    }

    public override Task<bool> IsLocalAsync(LocalModel model, CancellationToken cancellation) => Places.IsLmStudioAloneAsync(cancellation);

    public override async Task ReleaseAsync(LocalModel model, CancellationToken cancellation)
    {
        var found = (await Server.ReadAsync("/api/v1/models", null, SearchTime, cancellation).ConfigureAwait(false))
            .List("models").FirstOrDefault(other => other.Text("key") == model.Id);
        foreach (var instance in found.List("loaded_instances").Select(one => one.Text("id")).OfType<string>())
        {
            await Server.SendAsync("/api/v1/models/unload", new JsonObject { ["instance_id"] = instance }, SearchTime, cancellation).ConfigureAwait(false);
        }
    }

    public override async Task<AiInstall> InstallAsync(string id, long size, IProgress<double> progress, CancellationToken cancellation)
    {
        var answer = await Server.ReadAsync("/api/v1/models/download", new JsonObject { ["model"] = id }, SearchTime, cancellation).ConfigureAwait(false);
        var job = answer.Text("job_id");
        var silentLooks = 0;
        while (silentLooks < MostSilentLooks)
        {
            switch (answer.Text("status"))
            {
                case "completed" or "already_downloaded":
                    return AiInstall.Done;
                case "failed" or "paused":
                    return AiInstall.Cut;
                case null:
                    silentLooks++;
                    break;
                default:
                    silentLooks = 0;
                    if (answer.Whole("total_size_bytes") is > 0 and var total)
                    {
                        progress.Report(Math.Clamp(100.0 * answer.Whole("downloaded_bytes") / total, 0, 100));
                    }

                    break;
            }

            if (job is null)
            {
                return AiInstall.Cut;
            }

            await Task.Delay(DownloadPace, cancellation).ConfigureAwait(false);
            answer = await Server.ReadAsync($"/api/v1/models/download/status/{Uri.EscapeDataString(job)}", null, SearchTime, cancellation).ConfigureAwait(false);
        }

        return AiInstall.Cut;
    }
}
