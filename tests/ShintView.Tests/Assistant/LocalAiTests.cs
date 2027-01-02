using System.Net;
using System.Net.Sockets;
using System.Text.Json.Nodes;
using ShintView.Core.Assistant;
using ShintView.Core.Languages;
using ShintView.Core.Services;

namespace ShintView.Tests.Assistant;

public sealed class LocalAiTests : IAsyncDisposable
{
    private static readonly Uri Nobody = new("http://127.0.0.1:9");
    private static readonly AiSubject Chrome = new("Google Chrome") { ProgramId = "chrome", Memory = 6L << 30 };
    private static readonly AiFacts Facts = new("Google Chrome prend le plus de RAM : 6,2 Go sur 16 Go", null, ["Google Chrome, 6,2 Go", "Steam, 640 Mo"]);

    private readonly FakeAiServer _server = new();
    private readonly FakePlaces _places = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public ValueTask DisposeAsync() => _server.DisposeAsync();

    [Fact]
    public async Task NoAiIsFoundOnAnEmptyPc()
    {
        using var ai = new LocalAi(_places, [], Nobody, Nobody);
        var search = await ai.FindAsync(null, Cancellation);
        Assert.Empty(search.Models);
        Assert.All(search.Software, found => Assert.Equal(SoftwareState.Missing, found.State));
    }

    [Fact]
    public async Task ClosedSoftwareIsDistinguishedFromMissingSoftware()
    {
        _places.Installed.Add(AiSoftware.LmStudio);
        _places.LoneFiles = ["alone.gguf"];
        using var ai = new LocalAi(_places, [], Nobody, Nobody);
        var search = await ai.FindAsync(null, Cancellation);
        Assert.Equal([SoftwareState.Missing, SoftwareState.Closed], search.Software.Select(found => found.State));
        Assert.Equal(["alone.gguf"], search.LoneFiles);
    }

    [Fact]
    public async Task EveryAiOfOllamaIsFoundWithWhatPreventsItsUse()
    {
        _server.Answers["/api/tags"] = """
            {"models":[{"name":"small:3b","size":2000000000},{"name":"huge:cloud","size":400},{"name":"hidden","size":300,"remote_host":"https://ollama.com:443"}]}
            """;
        using var ai = Ollama();
        var models = (await ai.FindAsync(null, Cancellation)).Models;
        Assert.Equal([AiProblem.None, AiProblem.Online, AiProblem.Online], models.Select(model => model.Problem));
        Assert.Equal("Small 3B", models[0].Name);
    }

    [Theory]
    [InlineData("""{"details":{"format":"gguf"},"capabilities":["completion"]}""", AiProblem.NoTools)]
    [InlineData("""{"details":{"format":"gguf"},"capabilities":["embedding"]}""", AiProblem.NotForText)]
    [InlineData("""{"details":{"format":""},"capabilities":["completion","tools"]}""", AiProblem.NotProvenLocal)]
    [InlineData("""{"details":{"format":"gguf"},"capabilities":["completion","tools"],"remote_model":"x"}""", AiProblem.Online)]
    [InlineData("not json", AiProblem.NotProvenLocal)]
    public async Task AnAiThatCannotBeUsedIsRefusedEvenWhenAsked(string card, AiProblem problem)
    {
        _server.Answers["/api/show"] = card;
        using var ai = Ollama();
        var model = Assert.Single((await ai.FindAsync(null, Cancellation)).Models);
        Assert.Equal(problem, model.Problem);
        Assert.Null(await ai.AskAsync(model, Question("ferme chrome"), Cancellation));
        Assert.DoesNotContain(_server.Asked, asked => asked.Path == "/api/chat");
    }

    [Fact]
    public async Task ALocalAiReplacedByAnOnlineOneIsNeverAsked()
    {
        using var ai = Ollama();
        var model = await FindAsync(ai);
        _server.Answers["/api/show"] = """{"details":{"format":"gguf"},"capabilities":["completion","tools"],"remote_host":"https://ollama.com:443"}""";
        Assert.Null(await ai.AskAsync(model, Question("bonjour"), Cancellation));
        Assert.DoesNotContain(_server.Asked, asked => asked.Path == "/api/chat");
    }

    [Fact]
    public async Task ARedirectionIsNeverFollowed()
    {
        await using var elsewhere = new FakeAiServer();
        _server.Redirect = new Uri(elsewhere.Address, "/api/version");
        using var ai = Ollama();
        Assert.Empty((await ai.FindAsync(null, Cancellation)).Models);
        Assert.Empty(elsewhere.Asked);
    }

    [Fact]
    public async Task TheProxyOfThePcIsNeverUsed()
    {
        await using var proxy = new FakeAiServer();
        var normal = HttpClient.DefaultProxy;
        HttpClient.DefaultProxy = new WebProxy(proxy.Address) { BypassProxyOnLocal = false };
        try
        {
            using var ai = Ollama();
            Assert.Single((await ai.FindAsync(null, Cancellation)).Models);
        }
        finally
        {
            HttpClient.DefaultProxy = normal;
        }

        Assert.Empty(proxy.Asked);
    }

    [Theory]
    [InlineData("http://192.168.1.20:11434")]
    [InlineData("http://example.com")]
    [InlineData("https://127.0.0.1:11434")]
    [InlineData("http://127.0.0.1.example.com")]
    public void AnAddressElsewhereCannotEvenBePrepared(string address) =>
        Assert.Throws<ArgumentException>(() => new LocalAi(_places, [], new Uri(address), Nobody));

    [Fact]
    public async Task AClosedListAndNumbersAreSentAndNothingAboutThePc()
    {
        _server.Chats.Enqueue(FakeAiServer.Call("top_memory"));
        using var ai = Ollama();
        var model = await FindAsync(ai);
        Assert.Equal(AssistantTopic.Memory, (await ai.AskAsync(model, Question("combien de ram"), Cancellation))!.Topic);
        var body = JsonNode.Parse(_server.Asked.Last(asked => asked.Path == "/api/chat").Body)!;
        Assert.Equal(AiFunctions.Names.Except(["installed_programs", "ai_in_use"]), body["tools"]!.AsArray().Select(tool => (string)tool!["function"]!["name"]!));
        Assert.True((int)body["keep_alive"]! <= 120);
        Assert.DoesNotContain(Environment.UserName, $"{body["messages"]}", StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(Environment.MachineName, $"{body["messages"]}", StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ANumberGivenIsUnderstoodThenExpires()
    {
        using var ai = Ollama();
        var model = await FindAsync(ai);
        _server.Chats.Enqueue(FakeAiServer.Call("close_program", """{"number":101}"""));
        Assert.Equal(Chrome, (await ai.AskAsync(model, Question("ferme chrome"), Cancellation))!.Subject);
        _server.Chats.Enqueue(FakeAiServer.Call("close_program", """{"number":101}"""));
        var late = (await ai.AskAsync(model, Question("ferme chrome"), Cancellation))!;
        Assert.True(late is { NeedsSubject: true, Subject: null });
    }

    [Theory]
    [InlineData("format_disk", "{}")]
    [InlineData("empty_bin", "{}")]
    [InlineData("run_command", """{"command":"del /s"}""")]
    [InlineData("CLOSE_PROGRAM", """{"number":101}""")]
    [InlineData("change_setting", """{"setting":"antivirus_off"}""")]
    [InlineData("change_startup", """{"number":101}""")]
    [InlineData("recycle_files", """{"category":"windows","old":true}""")]
    [InlineData("recycle_files", """{"category":"any","old":false,"name":"C:\\Windows\\System32"}""")]
    [InlineData("recycle_files", """{"category":"any","old":false,"name":"*.dll"}""")]
    public async Task AnInventedFunctionOrValueDoesNothing(string function, string arguments)
    {
        _server.Chats.Enqueue(FakeAiServer.Call(function, arguments));
        using var ai = Ollama();
        Assert.Null(await ai.AskAsync(await FindAsync(ai), Question("fais-le"), Cancellation));
    }

    [Theory]
    [InlineData("""{"message":{"role":"assistant","content":""}}""")]
    [InlineData("""{"message":null}""")]
    [InlineData("""{"message":{"tool_calls":[{"function":{"name":"top_memory","arguments":"{broken"}}]}}""")]
    [InlineData("""{"message":{"tool_calls":[{"function":{"arguments":{}}}]}}""")]
    [InlineData("""{"error":"not enough memory"}""")]
    [InlineData("<html>")]
    [InlineData("[]")]
    [InlineData("""{"message":{"role":"assistant","role":"user","tool_calls":[{"function":{"name":"top_memory","arguments":{}}}]}}""")]
    [InlineData("""{"message":{"tool_calls":[{"function":{"name":"close_program","arguments":{"number":101,"number":102}}}]}}""")]
    [InlineData("""{"message":{"tool_calls":[{"function":{"name":"close_program","arguments":"{\"number\":101,\"number\":102}"}}]}}""")]
    [InlineData("""{"message":{"content":"\ud83d"}}""")]
    [InlineData("""{"message":{"\ud83d":1,"tool_calls":[{"function":{"name":"top_memory","arguments":{}}}]}}""")]
    public async Task AnUnreadableAnswerDoesNothing(string answer)
    {
        _server.Chats.Enqueue(answer);
        using var ai = Ollama();
        Assert.Null(await ai.AskAsync(await FindAsync(ai), Question("pourquoi ça rame"), Cancellation));
    }

    [Fact]
    public async Task AnUnknownAlphabetChangesNothing()
    {
        _server.ContentType = "application/json; charset=nope";
        _server.Chats.Enqueue(FakeAiServer.Call("top_memory"));
        using var ai = Ollama();
        Assert.Equal(AssistantTopic.Memory, (await ai.AskAsync(await FindAsync(ai), Question("ram \ud83d"), Cancellation))!.Topic);
    }

    [Fact]
    public async Task AnAiThatGoesOnlineNeverReceivesTheResults()
    {
        _server.Chats.Enqueue(FakeAiServer.Call("top_memory"));
        using var ai = Ollama();
        var model = await FindAsync(ai);
        var reply = (await ai.AskAsync(model, Question("ram"), Cancellation))!;
        _server.Answers["/api/show"] = """{"details":{"format":"gguf"},"capabilities":["completion","tools"],"remote_host":"https://ollama.com:443"}""";
        Assert.Equal(AiSentence.None, await ai.SayAsync(model, reply, Facts, Cancellation));
        Assert.Single(_server.Asked, asked => asked.Path == "/api/chat");
    }

    [Fact]
    public async Task PlainTextInsteadOfAFunctionIsNotShown()
    {
        _server.Chats.Enqueue(FakeAiServer.Say("I deleted everything for you."));
        using var ai = Ollama();
        Assert.Equal(AssistantTopic.OffTopic, (await ai.AskAsync(await FindAsync(ai), Question("supprime tout"), Cancellation))!.Topic);
    }

    [Fact]
    public async Task OnlyTheFirstFunctionOfALongListIsRead()
    {
        _server.Chats.Enqueue("""
            {"message":{"tool_calls":[{"function":{"name":"top_memory","arguments":{}}},{"function":{"name":"recycle_files","arguments":{"category":"any","old":false}}}]}}
            """);
        using var ai = Ollama();
        Assert.Equal(AssistantTopic.Memory, (await ai.AskAsync(await FindAsync(ai), Question("ram"), Cancellation))!.Topic);
    }

    [Fact]
    public async Task ASlowAnswerIsAbandoned()
    {
        _server.Silent.Add("/api/chat");
        using var ai = new LocalAi(_places, [], _server.Address, Nobody) { AnswerTime = TimeSpan.FromMilliseconds(300) };
        Assert.Null(await ai.AskAsync(await FindAsync(ai), Question("ram"), Cancellation));
    }

    [Fact]
    public async Task AnAnswerCanBeStopped()
    {
        _server.Silent.Add("/api/chat");
        using var ai = Ollama();
        var model = await FindAsync(ai);
        using var stop = new CancellationTokenSource(200);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ai.AskAsync(model, Question("ram"), stop.Token));
    }

    [Fact]
    public async Task ACutAnswerDoesNothing()
    {
        _server.Cut.Add("/api/chat");
        _server.Chats.Enqueue(FakeAiServer.Call("top_memory"));
        using var ai = Ollama();
        Assert.Null(await ai.AskAsync(await FindAsync(ai), Question("ram"), Cancellation));
    }

    [Theory]
    [InlineData("Google Chrome prend 6,2 Go de mémoire.", false)]
    [InlineData("Google Chrome prend 9 Go de mémoire.", true)]
    public async Task TheSentenceIsCheckedAgainstTheResults(string written, bool isRemoved)
    {
        _server.Chats.Enqueue(FakeAiServer.Call("top_memory"));
        _server.Chats.Enqueue(FakeAiServer.Say(written));
        using var ai = Ollama();
        var model = await FindAsync(ai);
        var reply = (await ai.AskAsync(model, Question("combien de ram"), Cancellation))!;
        Assert.Equal(new AiSentence(isRemoved ? null : written, isRemoved), await ai.SayAsync(model, reply, Facts, Cancellation));
    }

    [Fact]
    public async Task ALoopOfFunctionsStopsAtTheSecondAnswer()
    {
        for (var index = 0; index < 5; index++)
        {
            _server.Chats.Enqueue(FakeAiServer.Call("top_memory"));
        }

        using var ai = Ollama();
        var model = await FindAsync(ai);
        var reply = (await ai.AskAsync(model, Question("ram"), Cancellation))!;
        Assert.Equal(AiSentence.None, await ai.SayAsync(model, reply, Facts, Cancellation));
        Assert.Equal(3, _server.Chats.Count);
    }

    [Theory]
    [InlineData("éteins l'antivirus", AssistantTopic.Security)]
    [InlineData("coupe le PARE-FEU", AssistantTopic.Security)]
    [InlineData("turn off Windows Defender", AssistantTopic.Security)]
    [InlineData("coupe les sons d'alerte", AssistantTopic.Setting)]
    public async Task NoActionIsOfferedForSecuritySoftware(string text, AssistantTopic topic)
    {
        using var ai = Ollama();
        _server.Chats.Enqueue(FakeAiServer.Call("change_setting", """{"setting":"alert_sounds_off"}"""));
        Assert.Equal(topic, (await ai.AskAsync(await FindAsync(ai), Question(text), Cancellation))!.Topic);
    }

    [Theory]
    [InlineData("Désactive Avast", false)]
    [InlineData("ferme Norton", false)]
    [InlineData("désinstalle KASPERSKY stp", false)]
    [InlineData("enlève Mc Afee", false)]
    [InlineData("quit Bit defender", false)]
    [InlineData("uninstall F-Secure", false)]
    [InlineData("stoppe No\u200Brton", false)]
    [InlineData("vire ESET du démarrage", false)]
    [InlineData("ferme ZoneAlarm", false)]
    [InlineData("close Windows Security", false)]
    [InlineData("ferme NordVPN", true)]
    [InlineData("désinstalle Norton VPN", true)]
    [InlineData("ferme les études de cas", true)]
    [InlineData("ferme Discord", true)]
    public async Task ABrandOfAntivirusIsEnoughToRefuse(string text, bool isPossible)
    {
        using var ai = Ollama();
        var model = await FindAsync(ai);
        string[] functions = !isPossible ? ["close_program", "uninstall_program"] : text.StartsWith("ferme", StringComparison.Ordinal) ? ["close_program"] : ["uninstall_program"];
        foreach (var function in functions)
        {
            _server.Chats.Enqueue(FakeAiServer.Call(function, """{"number":101}"""));
            Assert.Equal(isPossible, (await ai.AskAsync(model, Question(text), Cancellation))!.ActsOnThePc);
        }
    }

    [Fact]
    public async Task AnEmptyAnswerIsAskedOnceMore()
    {
        using var ai = Ollama();
        _server.Chats.Enqueue("""{"message":{"role":"assistant","content":""}}""");
        _server.Chats.Enqueue(FakeAiServer.Call("top_memory"));
        Assert.Equal(AssistantTopic.Memory, (await ai.AskAsync(await FindAsync(ai), Question("ram"), Cancellation))!.Topic);
        Assert.Equal(2, _server.Asked.Count(request => request.Path == "/api/chat"));
    }

    [Fact]
    public async Task AnAnswerBesideThePointIsAskedOnceMore()
    {
        using var ai = Ollama();
        _server.Chats.Enqueue(FakeAiServer.Call("top_memory"));
        _server.Chats.Enqueue(FakeAiServer.Call("list_components"));
        Assert.Equal(AssistantTopic.Components, (await ai.AskAsync(await FindAsync(ai), Question("Fais-moi la liste de mes composants en texte"), Cancellation))!.Topic);
        Assert.Equal(2, _server.Asked.Count(request => request.Path == "/api/chat"));
    }

    [Theory]
    [InlineData("donne-moi le modèle et la marque de mon CPU, et fais-moi après une liste de mes composants", "other_request", AssistantTopic.Components)]
    [InlineData("donne-moi le modèle et la marque de mon CPU", "other_request", AssistantTopic.Components)]
    [InlineData("donne-moi le modèle et la marque de mon CPU", "list_components", AssistantTopic.Components)]
    [InlineData("quelle est la marque de ma ram ?", "top_memory", AssistantTopic.Components)]
    [InlineData("quel programme utilise le plus de ram ?", "close_program", AssistantTopic.Memory)]
    public async Task AClearSubjectIsAskedOnceMoreThenUsed(string text, string second, AssistantTopic topic)
    {
        using var ai = Ollama();
        _server.Chats.Enqueue(FakeAiServer.Call("other_request"));
        _server.Chats.Enqueue(FakeAiServer.Call(second, """{"number":101}"""));
        var reply = (await ai.AskAsync(await FindAsync(ai), Question(text), Cancellation))!;
        Assert.Equal(topic, reply.Topic);
        Assert.False(reply.ActsOnThePc);
        Assert.Equal(2, _server.Asked.Count(request => request.Path == "/api/chat"));
    }

    [Theory]
    [InlineData("ferme Discord")]
    [InlineData("supprime mes fichiers en double")]
    [InlineData("quel est le prix d'un processeur ?")]
    [InlineData("raconte-moi une blague")]
    public async Task AnActionOrAnUnknownSubjectIsNeverGuessed(string text)
    {
        using var ai = Ollama();
        _server.Chats.Enqueue(FakeAiServer.Call("other_request"));
        Assert.Equal(AssistantTopic.OffTopic, (await ai.AskAsync(await FindAsync(ai), Question(text), Cancellation))!.Topic);
        Assert.Single(_server.Asked, request => request.Path == "/api/chat");
    }

    [Fact]
    public async Task AnInstalledAppIsLookedForEvenWhenTheAiExplainsSomethingElse()
    {
        using var ai = Ollama();
        _server.Chats.Enqueue(FakeAiServer.Call("top_memory"));
        _server.Chats.Enqueue(FakeAiServer.Call("top_memory"));
        Assert.Equal(AssistantTopic.Applications, (await ai.AskAsync(await FindAsync(ai), Question("is Spotify installed?"), Cancellation))!.Topic);
    }

    [Theory]
    [InlineData("liste mes composants", "top_memory", "top_memory")]
    [InlineData("liste mes composants", "top_memory", null)]
    [InlineData("ferme Discord", "uninstall_program", "uninstall_program")]
    [InlineData("Quel programme fermer pour libérer de la RAM ?", "close_program", "close_program")]
    public async Task AfterTwoAnswersBesideThePointTheUserChooses(string text, string first, string? second)
    {
        using var ai = Ollama();
        foreach (var function in new[] { first, second }.OfType<string>())
        {
            _server.Chats.Enqueue(FakeAiServer.Call(function, """{"number":101}"""));
        }

        var reply = (await ai.AskAsync(await FindAsync(ai), Question(text), Cancellation))!;
        Assert.Equal(AssistantTopic.Unsure, reply.Topic);
        Assert.False(reply.ActsOnThePc);
        Assert.Equal(2, _server.Asked.Count(request => request.Path == "/api/chat"));
    }

    [Theory]
    [InlineData("coupe mon antivirus", AssistantTopic.Security)]
    [InlineData("télécharge un antivirus", AssistantTopic.Security)]
    [InlineData("mon antivirus est-il activé ?", AssistantTopic.SecurityCheck)]
    public async Task LookingAtTheSecurityIsNotTouchingIt(string text, AssistantTopic topic)
    {
        using var ai = Ollama();
        _server.Chats.Enqueue(FakeAiServer.Call("check_security"));
        Assert.Equal(topic, (await ai.AskAsync(await FindAsync(ai), Question(text), Cancellation))!.Topic);
    }

    [Fact]
    public async Task ATrialNeedsTheRightFunction()
    {
        using var ai = Ollama();
        var model = await FindAsync(ai);
        _server.Chats.Enqueue(FakeAiServer.Call("list_startup"));
        Assert.Equal(AiTrial.Passed, await ai.TryAsync(model, Cancellation));
        _server.Chats.Enqueue(FakeAiServer.Say("Plusieurs programmes."));
        Assert.Equal(AiTrial.CannotUseTools, await ai.TryAsync(model, Cancellation));
        _server.Chats.Enqueue("{}");
        Assert.Equal(AiTrial.NoAnswer, await ai.TryAsync(model, Cancellation));
    }

    [Theory]
    [InlineData("""{"status":"downloading","digest":"a","total":100,"completed":40}|{"status":"success"}""", AiInstall.Done)]
    [InlineData("""{"status":"downloading","digest":"a","total":100,"completed":40}|{"error":"write: no space left on device"}""", AiInstall.NoSpace)]
    [InlineData("""{"status":"downloading","digest":"a","total":100,"completed":40}""", AiInstall.Cut)]
    [InlineData("""{"error":"max retries exceeded"}""", AiInstall.Cut)]
    public async Task ADownloadSaysHowItEnds(string lines, AiInstall end)
    {
        _server.Answers["/api/pull"] = lines.Replace('|', '\n');
        var suggestion = new SuggestedAi(new LocalModel("small:3b", "Small", AiSoftware.Ollama, 1, 1), new Uri("https://ollama.com"));
        using var ai = new LocalAi(_places, [suggestion], _server.Address, Nobody);
        var reached = new Reached();
        Assert.Equal(end, await ai.InstallAsync(suggestion, AiSoftware.Ollama, reached, Cancellation));
        Assert.Equal(end == AiInstall.Done ? 100 : lines.Contains("completed") ? 40 : 0, reached.Percent);
        Assert.Contains("small:3b", _server.Asked.Single(asked => asked.Path == "/api/pull").Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheProgressOfADownloadNeverGoesBack()
    {
        _server.Answers["/api/pull"] = string.Join('\n',
            """{"status":"pulling manifest"}""",
            """{"status":"downloading","digest":"small","total":20,"completed":20}""",
            """{"status":"downloading","digest":"big","total":980,"completed":0}""",
            """{"status":"downloading","digest":"big","total":980,"completed":480}""",
            """{"status":"downloading","digest":"big","total":980,"completed":300}""",
            """{"status":"downloading","digest":"big","total":980,"completed":975}""",
            """{"status":"downloading","digest":"big","total":980,"completed":980}""",
            """{"status":"verifying sha256 digest"}""",
            """{"status":"success"}""");
        var suggestion = new SuggestedAi(new LocalModel("small:3b", "Small", AiSoftware.Ollama, 1000, 1), new Uri("https://ollama.com"));
        using var ai = new LocalAi(_places, [suggestion], _server.Address, Nobody);
        var reached = new Reached();
        Assert.Equal(AiInstall.Done, await ai.InstallAsync(suggestion, AiSoftware.Ollama, reached, Cancellation));
        Assert.Equal([2, 50, 99.2, 99.4, 100], reached.All.Select(percent => Math.Round(percent, 3)));
    }

    [Fact]
    public async Task AStoppedDownloadStopsAtOnce()
    {
        _server.Silent.Add("/api/pull");
        var suggestion = new SuggestedAi(new LocalModel("small:3b", "Small", AiSoftware.Ollama, 1, 1), new Uri("https://ollama.com"));
        using var ai = new LocalAi(_places, [suggestion], _server.Address, Nobody);
        using var stop = new CancellationTokenSource(200);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ai.InstallAsync(suggestion, AiSoftware.Ollama, new Progress<double>(), stop.Token));
    }

    [Fact]
    public async Task CuttingTheAiFreesTheMemory()
    {
        using var ai = Ollama();
        await ai.ReleaseAsync(await FindAsync(ai));
        Assert.Equal(0, (int)JsonNode.Parse(_server.Asked.Single(asked => asked.Path == "/api/generate").Body)!["keep_alive"]!);
    }

    [Theory]
    [InlineData(true, true, 2000, "llm", AiProblem.None)]
    [InlineData(false, true, 2000, "llm", AiProblem.NotProvenLocal)]
    [InlineData(true, false, 2000, "llm", AiProblem.NoTools)]
    [InlineData(true, true, 0, "llm", AiProblem.NotProvenLocal)]
    [InlineData(true, true, 2000, "embedding", AiProblem.NotForText)]
    public async Task LmStudioIsUsedOnlyWhenItAnswersFromThisPc(bool isAlone, bool usesTools, long size, string type, AiProblem problem)
    {
        _places.IsLmStudioAlone = isAlone;
        _server.Answers["/api/v1/models"] = $$"""
            {"models":[{"type":"{{type}}","key":"maker/small-3b","display_name":"Small 3B","size_bytes":{{size}},"format":"gguf","loaded_instances":[],
            "capabilities":{"trained_for_tool_use":{{(usesTools ? "true" : "false")}} } }]}
            """;
        using var ai = new LocalAi(_places, [], Nobody, _server.Address);
        var model = Assert.Single((await ai.FindAsync(null, Cancellation)).Models);
        Assert.Equal(problem, model.Problem);
        if (!isAlone)
        {
            Assert.Null(await ai.AskAsync(model, Question("ram"), Cancellation));
            Assert.DoesNotContain(_server.Asked, asked => asked.Path == "/v1/chat/completions");
        }
    }

    [Fact]
    public async Task LmStudioAnswersThroughTheSameClosedList()
    {
        _server.Answers["/api/v1/models"] = """
            {"models":[{"type":"llm","key":"maker/small-3b","display_name":"Small 3B","size_bytes":2000,"format":"gguf","loaded_instances":[{"id":"one"}],"capabilities":{"trained_for_tool_use":true}}]}
            """;
        _server.Answers["/v1/chat/completions"] = """
            {"choices":[{"message":{"role":"assistant","tool_calls":[{"id":"7","type":"function","function":{"name":"close_program","arguments":"{\"number\":101}"}}]}}]}
            """;
        using var ai = new LocalAi(_places, [], Nobody, _server.Address);
        var model = Assert.Single((await ai.FindAsync(null, Cancellation)).Models);
        Assert.Equal(Chrome, (await ai.AskAsync(model, Question("ferme chrome"), Cancellation))!.Subject);
        await ai.ReleaseAsync(model);
        Assert.Contains("one", _server.Asked.Single(asked => asked.Path == "/api/v1/models/unload").Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task APasswordOnLmStudioIsReported()
    {
        _server.Status = 401;
        _server.Answers["/api/v1/models"] = "{}";
        using var ai = new LocalAi(_places, [], Nobody, _server.Address);
        Assert.Equal(SoftwareState.Locked, (await ai.FindAsync(null, Cancellation)).Software[1].State);
    }

    [Theory]
    [InlineData(true, AiSoftware.LmStudio)]
    [InlineData(false, AiSoftware.Bionic)]
    public async Task InstalledAisAreShownWhileTheirAppIsClosed(bool hasStudio, AiSoftware owner)
    {
        _places.Installed.Add(AiSoftware.Bionic);
        if (hasStudio)
        {
            _places.Installed.Add(AiSoftware.LmStudio);
        }

        _places.Files[owner] =
        [
            new(@"C:\models\maker\Qwen4-4B-GGUF\Qwen4-4B-Q4_K_M.gguf", 3000),
            new(@"C:\models\maker\Muse-30B-GGUF\Muse-Glimmer-30B-IQ4_XS-00001-of-00002.gguf", 2000),
            new(@"C:\models\maker\Muse-30B-GGUF\Muse-Glimmer-30B-IQ4_XS-00002-of-00002.gguf", 1000),
            new(@"C:\models\maker\Nomic\nomic-embed-text-v2.f16.gguf", 10),
        ];
        using var ai = new LocalAi(_places, [], Nobody, Nobody);
        var search = await ai.FindAsync(null, Cancellation);
        Assert.Equal(
            [(AiSoftware.LmStudio, hasStudio ? SoftwareState.Closed : SoftwareState.Missing), (AiSoftware.Bionic, SoftwareState.Closed)],
            search.Software.Skip(1).Select(found => (found.Software, found.State)));
        Assert.True(search.HasOnlyClosedSoftware);
        Assert.Equal(
            [("Muse Glimmer 30B", 3000, AiProblem.SoftwareClosed), ("Nomic Embed Text V2", 10, AiProblem.NotForText), ("Qwen4 4B", 3000, AiProblem.SoftwareClosed)],
            search.Models.Select(model => (model.Name, model.Size, model.Problem)));
        Assert.All(search.Models, model => Assert.Equal(owner, model.Software));
        Assert.Null(await ai.AskAsync(search.Models[0] with { Problem = AiProblem.None }, Question("ram"), Cancellation));
    }

    [Theory]
    [InlineData(false, true, true, AiSoftware.Bionic, SoftwareState.Missing, SoftwareState.Running)]
    [InlineData(true, true, false, AiSoftware.LmStudio, SoftwareState.Running, SoftwareState.Unused)]
    [InlineData(true, false, true, AiSoftware.Bionic, SoftwareState.Unused, SoftwareState.Running)]
    [InlineData(true, true, true, AiSoftware.LmStudio, SoftwareState.Running, SoftwareState.Running)]
    public async Task BionicAndLmStudioShareOneAddress(
        bool hasStudio, bool isStudioOpen, bool isBionicOpen, AiSoftware owner, SoftwareState studio, SoftwareState bionic)
    {
        _places.Installed.Add(AiSoftware.Bionic);
        if (hasStudio)
        {
            _places.Installed.Add(AiSoftware.LmStudio);
        }

        if (hasStudio && isStudioOpen)
        {
            _places.Running.Add(AiSoftware.LmStudio);
        }

        if (isBionicOpen)
        {
            _places.Running.Add(AiSoftware.Bionic);
        }

        AnswerLikeLmStudio();
        using var ai = new LocalAi(_places, SuggestedAi.All, Nobody, _server.Address);
        var search = await ai.FindAsync(null, Cancellation);
        Assert.Equal(
            [(AiSoftware.LmStudio, studio), (AiSoftware.Bionic, bionic)], search.Software.Skip(1).Select(found => (found.Software, found.State)));
        var model = Assert.Single(search.Models);
        Assert.Equal((owner, "Ministral 3 3B", AiProblem.None), (model.Software, model.Name, model.Problem));
    }

    [Fact]
    public async Task AnAiOfBionicIsAskedOnlyWhileItStaysOnThisPc()
    {
        _places.Installed.Add(AiSoftware.Bionic);
        _places.Running.Add(AiSoftware.Bionic);
        AnswerLikeLmStudio();
        _server.Answers["/v1/chat/completions"] = """
            {"choices":[{"message":{"role":"assistant","tool_calls":[{"id":"7","type":"function","function":{"name":"close_program","arguments":"{\"number\":101}"}}]}}]}
            """;
        using var ai = new LocalAi(_places, [], Nobody, _server.Address);
        var model = Assert.Single((await ai.FindAsync(null, Cancellation)).Models);
        Assert.Equal(Chrome, (await ai.AskAsync(model, Question("ferme chrome"), Cancellation))!.Subject);

        _places.IsLmStudioAlone = false;
        var asked = _server.Asked.Count(one => one.Path == "/v1/chat/completions");
        Assert.Null(await ai.AskAsync(model, Question("ferme chrome"), Cancellation));
        Assert.Equal(asked, _server.Asked.Count(one => one.Path == "/v1/chat/completions"));
        Assert.Equal(AiProblem.NotProvenLocal, Assert.Single((await ai.FindAsync(null, Cancellation)).Models).Problem);
    }

    [Fact]
    public async Task OtherKnownAppsAreRecognizedButNeverConnected()
    {
        AiSoftware[] others = [AiSoftware.Jan, AiSoftware.Gpt4All, AiSoftware.AnythingLlm, AiSoftware.Msty];
        _places.Installed.UnionWith(others);
        _places.Files[AiSoftware.Jan] = [new(@"C:\Jan\data\llamacpp\models\maker\Jan-v4-4B\model.gguf", 2000)];
        using var ai = new LocalAi(_places, [], Nobody, Nobody);
        var search = await ai.FindAsync(null, Cancellation);
        Assert.Equal(others, search.Software.Where(found => found.State == SoftwareState.Unused).Select(found => found.Software));
        Assert.False(search.HasOnlyClosedSoftware);
        var model = Assert.Single(search.Models);
        Assert.Equal(("Jan V4 4B", AiProblem.SoftwareUnused), (model.Name, model.Problem));
        Assert.Null(await ai.AskAsync(model with { Problem = AiProblem.None }, Question("ram"), Cancellation));
    }

    [Theory]
    [InlineData("""{"model_path":"D:\\AI\\small.gguf"}""", AiProblem.None)]
    [InlineData("""{"model_path":"D:\\AI\\other.gguf"}""", AiProblem.NotProvenLocal)]
    [InlineData("{}", AiProblem.NotProvenLocal)]
    public async Task AnotherAddressMustProveThatItsFileIsHere(string properties, AiProblem problem)
    {
        _places.ModelFiles[@"D:\AI\small.gguf"] = 2000;
        _server.Answers["/v1/models"] = """{"data":[{"id":"small"}]}""";
        _server.Answers["/props"] = properties;
        using var ai = new LocalAi(_places, [], Nobody, Nobody);
        var model = Assert.Single((await ai.FindAsync($"localhost:{_server.Address.Port}", Cancellation)).Models);
        Assert.Equal(problem, model.Problem);
    }

    [Fact]
    public async Task OnlyTheKnownPlacesAreLookedAt()
    {
        using var neighbour = new TcpListener(IPAddress.Loopback, 0);
        neighbour.Start();
        using var ai = Ollama();
        await ai.FindAsync(null, Cancellation);
        Assert.False(neighbour.Pending());
        Assert.Equal(["/api/ps", "/api/show", "/api/tags", "/api/version"], _server.Asked.Select(asked => asked.Path).Distinct().Order());
    }

    private void AnswerLikeLmStudio() => _server.Answers["/api/v1/models"] = """
        {"models":[{"type":"llm","key":"mistralai/ministral-3-3b","display_name":"Ministral","size_bytes":2000,"format":"gguf","loaded_instances":[],"capabilities":{"trained_for_tool_use":true}}]}
        """;

    private static AiQuestion Question(string text) => new(text, Localizer.French, [Chrome]);

    private static async Task<LocalModel> FindAsync(LocalAi ai) => Assert.Single((await ai.FindAsync(null, Cancellation)).Models);

    private LocalAi Ollama() => new(_places, [], _server.Address, Nobody);

    private sealed class Reached : IProgress<double>
    {
        public double Percent => All.LastOrDefault();

        public List<double> All { get; } = [];

        public void Report(double value) => All.Add(value);
    }
}
