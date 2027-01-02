using Avalonia.Headless.XUnit;
using ShintView.App.ViewModels;
using ShintView.Core.Assistant;
using ShintView.Core.Hardware;
using ShintView.Core.Services;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Screens;

public sealed class AiChoiceTests
{
    [AvaloniaTheory]
    [InlineData("127.0.0.1:8080", "http://127.0.0.1:8080/")]
    [InlineData("localhost:1234", "http://127.0.0.1:1234/")]
    [InlineData("http://localhost:11434", "http://127.0.0.1:11434/")]
    [InlineData("[::1]:8080", "http://[::1]:8080/")]
    public void AnAddressOnThisPcIsAccepted(string text, string expected)
    {
        Assert.True(LocalAddress.TryRead(text, out var address));
        Assert.Equal(expected, address!.AbsoluteUri);
    }

    [AvaloniaTheory]
    [InlineData("")]
    [InlineData("192.168.1.20:11434")]
    [InlineData("0.0.0.0:11434")]
    [InlineData("example.com")]
    [InlineData("http://localhost.example.com:8080")]
    [InlineData("http://127.0.0.1@example.com:8080")]
    [InlineData("http://user:secret@127.0.0.1:8080")]
    [InlineData("https://api.openai.com/v1")]
    [InlineData("file:///C:/Windows")]
    public void AnyOtherAddressIsRefused(string text)
    {
        Assert.False(LocalAddress.TryRead(text, out _));

        using var scene = Choose(SampleAi.Nothing, out var choice);
        var searches = scene.Ai.Addresses.Count;
        choice.Address = text;
        choice.UseAddressCommand.Execute(null);
        Assert.True(choice.IsAddressRefused);
        Assert.Equal(searches, scene.Ai.Addresses.Count);
    }

    [AvaloniaFact]
    public void OnlyOneAiIsChosenAndUnusableOnesCannotBe()
    {
        using var scene = Choose(SampleAi.Several, out var choice);
        Assert.Equal(4, choice.UsableCount);
        Assert.False(choice.ConnectCommand.CanExecute(null));
        Assert.All(choice.Cards.TakeLast(2), card => Assert.False(card.IsUsable));
        Assert.Equal(
            "It answers over the internet. ShintView only accepts AIs that stay on your PC.",
            choice.Cards.Single(card => card.Model == SampleAi.Online).Opinion);

        choice.Cards[0].IsSelected = true;
        Assert.True(choice.ConnectCommand.CanExecute(null));
        choice.ConnectCommand.Execute(null);
        Scene.Settle();
        Assert.Equal(SampleAi.Ministral, scene.Assistant.Model);
    }

    [AvaloniaFact]
    public void TheOpinionDependsOnThePc()
    {
        using var scene = Choose(SampleAi.Several, out var choice);
        Assert.Equal("Suits your PC", OpinionOf(choice, SampleAi.Ministral));
        Assert.Equal("A bit heavy", OpinionOf(choice, SampleAi.Llama));
        Assert.Equal("Too heavy", OpinionOf(choice, SampleAi.Mistral));
        Assert.Equal(AiFit.TooHeavy, AiAdvice.FitFor(SampleAi.Ministral, new PcStrength(SamplePc.Weak.Snapshot.MemoryTotal, 0)));
    }

    [AvaloniaFact]
    public void ATooHeavyAiIsConnectedOnlyAfterAWarning()
    {
        using var scene = Choose(SampleAi.Several, out var choice);
        choice.Cards.Single(card => card.Model == SampleAi.Mistral).IsSelected = true;
        choice.ConnectCommand.Execute(null);
        Assert.Equal("Mistral Small 24B is too heavy for your PC", scene.Shell.Dialog!.Title);
        scene.Shell.Dialog.CancelCommand.Execute(null);
        Scene.Settle();
        Assert.False(scene.Assistant.IsConnected);
    }

    [AvaloniaFact]
    public void AShortageOfMemoryIsAnnounced()
    {
        using var scene = Choose(SampleAi.One, out var choice, SamplePc.High);
        choice.ConnectCommand.Execute(null);
        Assert.Equal("There is little memory left for Ministral 3 3B", scene.Shell.Dialog!.Title);
        scene.Shell.Dialog.ConfirmCommand.Execute(null);
        Scene.Settle();
        Assert.True(scene.Assistant.IsConnected);
    }

    [AvaloniaTheory]
    [InlineData(AiTrial.NoAnswer, "did not answer the quick test")]
    [InlineData(AiTrial.CannotUseTools, "could not use ShintView's features")]
    public void AnAiThatFailsTheTestIsNotConnected(AiTrial trial, string reason)
    {
        using var scene = Choose(SampleAi.One, out var choice);
        scene.Ai.Trial = trial;
        choice.ConnectCommand.Execute(null);
        Scene.Settle();
        Assert.False(scene.Assistant.IsConnected);
        Assert.Contains(reason, choice.TrialText, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void TheTestCanBeStopped()
    {
        using var scene = Choose(SampleAi.One, out var choice);
        scene.Ai.PendingTrial = new TaskCompletionSource();
        choice.ConnectCommand.Execute(null);
        Assert.True(choice.IsTrying);
        choice.StopTrialCommand.Execute(null);
        Scene.Settle();
        Assert.False(choice.IsTrying);
        Assert.False(scene.Assistant.IsConnected);
    }

    [AvaloniaFact]
    public void AClosedAppIsOfferedForOpening()
    {
        using var scene = Choose(SampleAi.Closed, out var choice);
        Assert.Equal("Your AI app is not ready", choice.NothingTitle);
        Assert.True(choice.NeedsStudioHelp);
        Assert.Contains("Mistral-7B-Instruct-Q4.gguf", choice.LoneFilesText, StringComparison.Ordinal);
        choice.Suggestion!.InstallCommand.Execute(null);
        Assert.Equal("Open Ollama or LM Studio first", scene.Shell.Dialog!.Title);
        scene.Shell.Dialog.ConfirmCommand.Execute(null);

        choice.OpenSoftwareCommand.Execute(choice.Software[0]);
        Scene.Settle();
        Assert.StartsWith("Ollama is not answering yet", choice.OpeningText, StringComparison.Ordinal);

        scene.Ai.SearchOnceOpened = SampleAi.One;
        choice.OpenSoftwareCommand.Execute(choice.Software[0]);
        Scene.Settle();
        Assert.Null(choice.OpeningText);
        Assert.Equal(1, choice.UsableCount);
    }

    [AvaloniaFact]
    public void TheDownloadStartsOnlyAfterTheConfirmation()
    {
        using var scene = Choose(SampleAi.OnlySoftware, out var choice);
        var suggestion = choice.Suggestion!;
        suggestion.InstallCommand.Execute(null);
        Assert.Contains(scene.Shell.Dialog!.Facts, fact => fact.Value == "2.8\u00a0GB");
        scene.Shell.Dialog.CancelCommand.Execute(null);
        Scene.Settle();
        Assert.Empty(scene.Ai.Installed);

        suggestion.InstallCommand.Execute(null);
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
        Assert.Equal([AiSoftware.Ollama], scene.Ai.Installed);
        Assert.True(suggestion.IsAlreadyHere);
        Assert.Equal(SampleAi.Ministral, choice.Selected!.Model);
    }

    [AvaloniaFact]
    public void TheDownloadCanBeCancelledAndTriedAgain()
    {
        using var scene = Choose(SampleAi.OnlySoftware, out var choice);
        var suggestion = choice.Suggestion!;
        scene.Ai.PendingInstall = new TaskCompletionSource<AiInstall>();
        suggestion.InstallCommand.Execute(null);
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
        Assert.True(suggestion.IsInstalling);
        suggestion.CancelCommand.Execute(null);
        Scene.Settle();
        Assert.Equal(SuggestionState.Cancelled, suggestion.State);
        Assert.True(suggestion.CanInstall);
    }

    [AvaloniaFact]
    public void ADownloadOfLmStudioCanAlwaysBeLeft()
    {
        using var scene = Choose(OnlyLmStudio, out var choice);
        var suggestion = Download(scene, choice);
        Assert.Equal("Stop following", suggestion.StopText);
        suggestion.CancelCommand.Execute(null);
        Scene.Settle();
        Assert.False(suggestion.IsInstalling);
        Assert.Contains("LM Studio may continue it", suggestion.Problem, StringComparison.Ordinal);
        Assert.Contains("To cancel it, open LM Studio", suggestion.Problem, StringComparison.Ordinal);
        Assert.True(suggestion.CanInstall);
    }

    [AvaloniaFact]
    public void ABlockedDownloadIsSaidAfterTwoMinutes()
    {
        var clock = new SampleTimer();
        using var scene = Choose(OnlyLmStudio, out var choice, clock: clock);
        var suggestion = Download(scene, choice);
        Wait(119);
        Assert.False(suggestion.IsStalled);
        scene.Ai.Progress!.Report(12);
        Scene.Settle();
        Wait(119);
        Assert.False(suggestion.IsStalled);
        scene.Ai.Progress.Report(12);
        Scene.Settle();
        Wait(1);
        Assert.True(suggestion.IsStalled);
        Assert.True(suggestion.IsInstalling);

        suggestion.KeepWaitingCommand.Execute(null);
        Assert.False(suggestion.IsStalled);
        Wait(120);
        Assert.True(suggestion.IsStalled);
        scene.Ai.Progress.Report(13);
        Scene.Settle();
        Assert.False(suggestion.IsStalled);
        suggestion.CancelCommand.Execute(null);
        Scene.Settle();
        Assert.Equal(SuggestionState.NoLongerFollowed, suggestion.State);

        void Wait(int seconds)
        {
            clock.Now += TimeSpan.FromSeconds(seconds);
            clock.Fire();
            Scene.Settle();
        }
    }

    [AvaloniaFact]
    public void NothingIsDownloadedWithoutEnoughSpace()
    {
        using var scene = Choose(SampleAi.OnlySoftware, out var choice);
        scene.Ai.FreeSpace = 4L << 30;
        choice.Suggestion!.InstallCommand.Execute(null);
        Assert.Null(scene.Shell.Dialog);
        Assert.Equal(SuggestionState.NoSpace, choice.Suggestion.State);
        Assert.Empty(scene.Ai.Installed);
    }

    [AvaloniaFact]
    public void WithoutAnyAppTwoStepsLeadToTheDownload()
    {
        using var scene = Choose(SampleAi.Nothing, out var choice);
        var suggestion = choice.Suggestion!;
        suggestion.InstallCommand.Execute(null);
        Assert.True(suggestion.NeedsSoftware);
        suggestion.OpenOllamaPageCommand.Execute(null);
        Assert.Equal([new Uri("https://ollama.com/download")], scene.Browser.Opened);

        suggestion.ResumeCommand.Execute(null);
        Scene.Settle();
        Assert.StartsWith("Ollama is not on your PC yet", suggestion.Problem, StringComparison.Ordinal);

        scene.Ai.Search = SampleAi.OnlySoftware;
        suggestion.ResumeCommand.Execute(null);
        Scene.Settle();
        Assert.Equal("Download Ministral 3 3B?", scene.Shell.Dialog!.Title);
    }

    [AvaloniaFact]
    public void WithoutASuggestionTheWayToGetAnAiIsStillExplained()
    {
        using var scene = new Scene(suggestsAnAi: false);
        scene.OpenAssistant(SampleAi.Nothing).ChooseAiCommand.Execute(null);
        Assert.False(scene.Assistant.Choice.HasSuggestion);
        Assert.StartsWith("To add one, install Ollama or LM Studio", scene.Assistant.Choice.NothingText, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void TheAisOfBionicAreShownWhileItIsClosed()
    {
        using var scene = Choose(SampleAi.BionicClosed, out var choice);
        Assert.Equal(2, choice.Cards.Count);
        Assert.All(choice.Cards, card => Assert.Equal("Installed. Bionic is not ready yet: follow the help below.", card.Opinion));
        Assert.False(choice.CanChoose);
        Assert.Equal("Your AI app is not ready", choice.NothingTitle);
        Assert.True(choice.FindsNothing);
        Assert.True(choice.NeedsBionicHelp);
        Assert.False(choice.NeedsStudioHelp);
        Assert.Equal("Bionic, Installed, but not ready", choice.Software[^1].ToString());
        Assert.True(choice.Software[^1].CanOpen);

        choice.Suggestion!.InstallCommand.Execute(null);
        Assert.True(choice.Suggestion.NeedsSoftware);
        Assert.Null(scene.Shell.Dialog);
    }

    [AvaloniaFact]
    public void OtherAppsAreRecognizedAndOllamaOrLmStudioIsAdvised()
    {
        using var scene = Choose(SampleAi.OnlyJan, out var choice);
        Assert.Equal("Installed with Jan. ShintView cannot connect to it.", Assert.Single(choice.Cards).Opinion);
        Assert.StartsWith("To use one in ShintView, install Ollama or LM Studio", choice.NothingText, StringComparison.Ordinal);
        Assert.True(choice.NeedsSuggestion);
        Assert.False(choice.Software[^1].CanOpen);
        Assert.False(choice.ConnectCommand.CanExecute(null));
    }

    [AvaloniaFact]
    public void LmStudioAndBionicOpenTogetherAreExplained()
    {
        using var scene = Choose(SampleAi.BothOpen, out var choice);
        Assert.True(choice.HasTwoStudios);
        Assert.False(choice.CanChoose);
        Assert.False(choice.NeedsBionicHelp);
    }

    [AvaloniaFact]
    public void APasswordIsExplained()
    {
        using var scene = Choose(SampleAi.Nothing with { Software = [new(AiSoftware.LmStudio, SoftwareState.Locked)] }, out var choice);
        Assert.StartsWith("LM Studio asks for a password", choice.LockedText, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void AWeakPcIsToldWithoutAnInstallButton()
    {
        using var scene = Choose(SampleAi.Nothing, out var choice, SamplePc.Weak);
        Assert.Equal(SuggestionState.TooHeavy, choice.Suggestion!.State);
        Assert.False(choice.Suggestion.CanInstall);
    }

    [AvaloniaFact]
    public void WithoutABigGraphicsCardTheLightAiIsAdvised()
    {
        using var scene = Choose(SampleAi.OnlySoftware, out var choice);
        Assert.Equal(["Light", "Balanced", "Powerful"], choice.Suggestions.Select(one => one.Level));
        Assert.Equal("Light", Assert.Single(choice.Suggestions, one => one.IsBest).Level);
        Assert.Same(choice.Suggestions[0], choice.Suggestion);
        Assert.StartsWith("The fastest on your PC", choice.Suggestion!.Why, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void TheLevelChosenByTheUserIsKeptAndDownloaded()
    {
        using var scene = Choose(SampleAi.OnlySoftware, out var choice);
        choice.Suggestions[1].IsSelected = true;
        Assert.Same(choice.Suggestions[1], choice.Suggestion);
        Assert.False(choice.Suggestions[0].IsSelected);
        choice.SearchAgainCommand.Execute(null);
        Scene.Settle();
        Assert.Same(choice.Suggestions[1], choice.Suggestion);
        Assert.Empty(scene.Ai.Installed);

        Download(scene, choice);
        Assert.False(choice.CanChangeLevel);
        Assert.Equal([choice.Suggestions[1].Model.Id], scene.Ai.Suggested.Select(one => one.Model.Id));
    }

    [AvaloniaFact]
    public void NothingIsSaidAboutThePcBeforeItIsKnown()
    {
        using var scene = new Scene(state: SamplePc.Calm);
        var search = scene.Ai.PendingSearch = new TaskCompletionSource();
        scene.OpenAssistant(SampleAi.OnlySoftware).ChooseAiCommand.Execute(null);
        Scene.Settle();
        var suggestions = scene.Assistant.Choice.Suggestions;
        Assert.DoesNotContain(suggestions, one => one.HasOpinion || one.IsBest);
        Assert.Null(suggestions[1].Why);

        search.SetResult();
        Scene.Settle();
        Assert.All(suggestions, one => Assert.NotNull(one.Opinion));
        Assert.All(suggestions, one => Assert.NotNull(one.Why));
    }

    [AvaloniaFact]
    public void AGraphicsCardThatDoesNotAnswerBlocksNothing()
    {
        using var scene = new Scene(state: SamplePc.Calm);
        scene.Hardware.Broken.Add(PartKind.Graphics);
        scene.OpenAssistant(SampleAi.One).ChooseAiCommand.Execute(null);
        Scene.Settle();
        Assert.Equal("Light", Assert.Single(scene.Assistant.Choice.Suggestions, one => one.IsBest).Level);
    }

    private static string OpinionOf(AiChoiceViewModel choice, LocalModel model) => choice.Cards.Single(card => card.Model == model).Opinion;

    private static AiSearch OnlyLmStudio { get; } = SampleAi.Nothing with
    {
        Software = [new(AiSoftware.Ollama, SoftwareState.Missing), new(AiSoftware.LmStudio, SoftwareState.Running)],
    };

    private static SuggestionViewModel Download(Scene scene, AiChoiceViewModel choice)
    {
        scene.Ai.PendingInstall = new TaskCompletionSource<AiInstall>();
        choice.Suggestion!.InstallCommand.Execute(null);
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
        Assert.True(choice.Suggestion.IsInstalling);
        return choice.Suggestion;
    }

    private static Scene Choose(AiSearch search, out AiChoiceViewModel choice, SampleState? state = null, TimeProvider? clock = null, ExamplePc? pc = null)
    {
        var scene = new Scene(state: state ?? SamplePc.Calm, clock: clock);
        scene.Hardware.Pc = pc ?? ExamplePc.Laptop;
        scene.OpenAssistant(search).ChooseAiCommand.Execute(null);
        Scene.Settle();
        choice = scene.Assistant.Choice;
        return scene;
    }
}
