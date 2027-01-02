using Avalonia.Headless.XUnit;
using ShintView.App.ViewModels;
using ShintView.Core.Assistant;
using ShintView.Core.Disk;
using ShintView.Core.Services;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Screens;

public sealed class AssistantTests
{
    [AvaloniaTheory]
    [InlineData(AssistantTopic.Slowness, "Votre PC risque de ramer : la mémoire est presque pleine", 3)]
    [InlineData(AssistantTopic.Memory, "Google Chrome prend le plus de RAM : 6,2 Go sur 16 Go", 3)]
    [InlineData(AssistantTopic.Processor, "Google Chrome utilise le plus le processeur : 8 %", 3)]
    [InlineData(AssistantTopic.Space, "Vos jeux prennent le plus de place : 143 Go", 5)]
    [InlineData(AssistantTopic.OldFiles, "Vos gros fichiers anciens prennent 169 Go", 5)]
    [InlineData(AssistantTopic.Duplicates, "Oui. Vos doublons prennent 14,3 Go pour rien", 4)]
    [InlineData(AssistantTopic.Growth, "Le dossier Local a le plus grossi : 9,1 Go de plus depuis le 2 mars 2026", 2)]
    [InlineData(AssistantTopic.Startup, "6 programmes se lancent avec Windows", 6)]
    public void EveryReadyQuestionIsAnsweredWithoutAi(AssistantTopic topic, string headline, int rows)
    {
        using var scene = new Scene(language: "fr");
        scene.ScanDisk();
        var assistant = scene.OpenAssistant();
        assistant.AskQuestionCommand.Execute(ReadyQuestion.All.Single(question => question.Topic == topic));
        Scene.Settle();
        Assert.Equal(headline, assistant.Answer!.Headline.Replace('\u00a0', ' ').Replace('\u202f', ' '));
        Assert.Equal(rows, assistant.Answer.Rows.Count);
        Assert.Null(assistant.Answer.Source);
        Assert.Empty(scene.Ai.Asked);
        Assert.Null(scene.Shell.Dialog);
    }

    [AvaloniaFact]
    public void AQuestionAboutTheDiskOffersToScanFirst()
    {
        using var scene = new Scene();
        var assistant = scene.OpenAssistant();
        Ask(scene, AssistantTopic.Space);
        Assert.Equal(AnswerState.NeedsScan, assistant.Answer!.State);
        Assert.Empty(scene.Disk.ScannedRoots);

        assistant.ScanCommand.Execute(null);
        Scene.Settle();
        Assert.Equal(AnswerState.Ready, assistant.Answer.State);
        Assert.Equal([SampleDisk.Main.Root], scene.Disk.ScannedRoots);
    }

    [AvaloniaFact]
    public void AStoppedScanComesBackToTheOffer()
    {
        using var scene = new Scene();
        scene.Disk.PendingScan = new TaskCompletionSource<DiskTree>();
        var assistant = scene.OpenAssistant();
        Ask(scene, AssistantTopic.OldFiles);
        assistant.ScanCommand.Execute(null);
        Scene.Settle();
        Assert.Equal(AnswerState.Scanning, assistant.Answer!.State);
        assistant.StopScanCommand.Execute(null);
        Scene.Settle();
        Assert.Equal(AnswerState.NeedsScan, assistant.Answer.State);
    }

    [AvaloniaFact]
    public void TheTextFieldAppearsOnlyWithAnAi()
    {
        using var scene = new Scene();
        var assistant = scene.OpenAssistant();
        Assert.False(assistant.IsConnected);
        Assert.True(assistant.ShowsInvitation);
        scene.Connect();
        Assert.True(assistant.IsConnected);
        Assert.False(assistant.ShowsInvitation);
        assistant.DisconnectCommand.Execute(null);
        Assert.False(assistant.IsConnected);
    }

    [AvaloniaFact]
    public void TheAnswerOfTheAiIsLabelled()
    {
        using var scene = new Scene(state: SamplePc.WithAi);
        var assistant = scene.Connect();
        scene.Ai.Reply = new AssistantReply(AssistantTopic.Memory);
        scene.Ai.Sentence = new AiSentence("Chrome uses the most.", WasRemoved: false);
        scene.Ask("what eats my ram");
        Assert.StartsWith($"{assistant.Answer!.Rows[0].Name} uses the most RAM", assistant.Answer.Headline, StringComparison.Ordinal);
        Assert.Equal("Chrome uses the most.", assistant.Answer.Sentence.Text);
        Assert.Equal("Sentence written by the AI. The results come from ShintView.", assistant.Answer.Source);
        Assert.Equal(3, assistant.Answer.Rows.Count);
        Assert.Equal("The AI you are using", assistant.Answer.Rows[0].Detail);
        Assert.Contains("including the AI you are using", assistant.Answer.Detail, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void ARemovedSentenceIsReplacedByTheRealResult()
    {
        using var scene = new Scene();
        var assistant = scene.Connect();
        scene.Ai.Reply = new AssistantReply(AssistantTopic.Memory);
        scene.Ai.Sentence = new AiSentence(null, WasRemoved: true);
        scene.Ask("how much ram");
        Assert.StartsWith("Google Chrome uses the most RAM", assistant.Answer!.Headline, StringComparison.Ordinal);
        Assert.Contains("removed the AI's sentence", assistant.Answer.Source, StringComparison.Ordinal);
    }

    [AvaloniaTheory]
    [InlineData("Les 2 programmes les plus gourmands en RAM", null, 2, "Ces 2 programmes utilisent ensemble 6,7 Go de RAM.")]
    [InlineData("Les 2 programmes les plus gourmands en RAM", 3, 2, "Ces 2 programmes utilisent ensemble 6,7 Go de RAM.")]
    [InlineData("les programmes gourmands en RAM", 4, 4, null)]
    [InlineData("les programmes gourmands en RAM", null, 3, null)]
    [InlineData("le seul programme le plus gourmand en RAM", null, 1, "")]
    public void TheNumberAskedIsTheNumberShown(string question, int? chosenByTheAi, int rows, string? detail)
    {
        using var scene = new Scene(language: "fr");
        var assistant = scene.Connect();
        scene.Ai.Reply = new AssistantReply(AssistantTopic.Memory) { Count = chosenByTheAi };
        scene.Ask(question);
        Assert.Equal(rows, assistant.Answer!.Rows.Count);
        Assert.Equal(rows, scene.Ai.Facts!.Rows.Count);
        if (detail is not null)
        {
            Assert.Equal(detail, (assistant.Answer.Detail ?? "").Replace('\u00a0', ' '));
        }
    }

    [AvaloniaTheory]
    [InlineData("the 50 programs using the most RAM", "There are no more.")]
    public void AskingForTooMuchIsSaid(string question, string note)
    {
        using var scene = new Scene();
        var assistant = scene.Connect();
        scene.Ai.Reply = new AssistantReply(AssistantTopic.Memory);
        scene.Ask(question);
        Assert.Contains(note, assistant.Answer!.Detail, StringComparison.Ordinal);
        Assert.True(assistant.Answer.Rows.Count <= RequestedCount.Most);
    }

    [AvaloniaFact]
    public void TheNumberOfFilesIsFollowedToo()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        var assistant = scene.Connect();
        scene.Ai.Reply = new AssistantReply(AssistantTopic.Files) { Files = new FileSearch(FileCategory.Videos, IsOld: false, null) };
        scene.Ask("show my two biggest videos");
        Assert.Equal(2, assistant.Answer!.Rows.Count);
        Assert.Contains("Here are the first 2.", assistant.Answer.Detail, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void AnAnswerCanBeStoppedAndTriedAgain()
    {
        using var scene = new Scene();
        var assistant = scene.Connect();
        scene.Ai.PendingReply = new TaskCompletionSource();
        scene.Ask("why is it slow");
        Assert.Equal(AnswerState.Thinking, assistant.Answer!.State);
        assistant.StopThinkingCommand.Execute(null);
        Scene.Settle();
        Assert.Equal(AssistantScreen.Questions, assistant.Screen);

        scene.Ai.PendingReply = null;
        scene.Ai.AnswersNothing = true;
        scene.Ask("why is it slow");
        Assert.Equal(AnswerState.Failed, assistant.Answer!.State);
        scene.Ai.AnswersNothing = false;
        assistant.RetryCommand.Execute(null);
        Scene.Settle();
        Assert.Equal(AnswerState.Ready, assistant.Answer!.State);
    }

    [AvaloniaFact]
    public void StoppingTheSentenceKeepsTheResults()
    {
        using var scene = new Scene();
        var assistant = scene.Connect();
        scene.Ai.PendingSentence = new TaskCompletionSource();
        scene.Ask("how much ram");
        Assert.Equal(AnswerState.Thinking, assistant.Answer!.State);
        assistant.StopThinkingCommand.Execute(null);
        Scene.Settle();
        Assert.Equal(AnswerState.Ready, assistant.Answer.State);
        Assert.Equal(3, assistant.Answer.Rows.Count);
        Assert.Null(assistant.Answer.Source);
    }

    [AvaloniaFact]
    public void CuttingTheAiFreesItAndForgetsIt()
    {
        using var scene = new Scene();
        var assistant = scene.Connect();
        Assert.Equal(assistant.Model!.Id, scene.Shell.Preferences.ChosenAi!.Id);
        var model = assistant.Model;
        assistant.DisconnectCommand.Execute(null);
        Assert.Equal([model], scene.Ai.Released);
        Assert.Null(scene.Shell.Preferences.ChosenAi);
    }

    [AvaloniaFact]
    public void AnOffTopicQuestionSaysWhatTheAssistantCanDo()
    {
        using var scene = new Scene();
        var assistant = scene.Connect();
        scene.Ask("what is the weather");
        Assert.Equal("I cannot answer that question", assistant.Answer!.Headline);
        Assert.Contains("I can tell you", assistant.Answer.Detail, StringComparison.Ordinal);
        Assert.Empty(assistant.Answer.Rows);
        Assert.Null(assistant.Answer.MainAction);
        Assert.Equal(3, assistant.Answer.Close.Count);
    }

    [AvaloniaFact]
    public void AVagueQuestionOffersCloseOnesThatAnswerAtOnce()
    {
        using var scene = new Scene();
        var assistant = scene.Connect();
        scene.Ai.Reply = new AssistantReply(AssistantTopic.Unsure);
        scene.Ask("my components list maybe");
        Assert.Equal("I am not sure I understood", assistant.Answer!.Headline);
        Assert.Null(assistant.Answer.MainAction);
        Assert.Null(scene.Shell.Dialog);
        assistant.AskQuestionCommand.Execute(assistant.Answer.Close[0]);
        Scene.Settle();
        Assert.Equal("Here are the parts of your PC", assistant.Answer!.Headline);
        Assert.Single(scene.Ai.Asked);
    }

    [AvaloniaFact]
    public void TheComponentsAreListedAndCopiedWithoutSerialNumber()
    {
        using var scene = new Scene(language: "fr");
        var assistant = scene.Connect();
        scene.Ai.Reply = new AssistantReply(AssistantTopic.Components);
        scene.Ask("Fais-moi la liste de mes composants en texte");
        Assert.Equal("Voici les composants de votre PC", assistant.Answer!.Headline);
        Assert.Equal(scene.Shell.Components.Rows.Select(row => row.Sentence), assistant.Answer.Rows.Select(row => row.Text));
        Assert.Null(assistant.Answer.Source);
        string? copied = null;
        Scene.WaitFor(assistant.Answer.Parts!.CopyAsync(text =>
        {
            copied = text;
            return Task.CompletedTask;
        }));
        Assert.Equal(scene.Shell.Components.Sheet, copied);
        Assert.DoesNotContain("Camille", copied, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("série", copied, StringComparison.OrdinalIgnoreCase);
    }

    [AvaloniaTheory]
    [InlineData(AssistantTopic.Components, "Here are the parts of your PC")]
    [InlineData(AssistantTopic.FreeSpace, " free on ")]
    [InlineData(AssistantTopic.SecurityCheck, "")]
    [InlineData(AssistantTopic.Changes, "Nothing has changed")]
    [InlineData(AssistantTopic.Updates, "updates")]
    public void TheNewQuestionsAreAnsweredWithoutAi(AssistantTopic topic, string headline)
    {
        using var scene = new Scene();
        var assistant = scene.OpenAssistant();
        Scene.WaitFor(assistant.AskReadyAsync(topic));
        Assert.Equal(AnswerState.Ready, assistant.Answer!.State);
        Assert.Contains(headline, assistant.Answer.Headline, StringComparison.Ordinal);
        Assert.NotNull(assistant.Answer.Action);
        Assert.Null(assistant.Answer.MainAction);
        Assert.Empty(scene.Ai.Asked);
        Assert.False(scene.Shell.Programs.Software!.HasSearched);
        assistant.Answer.Action.Command.Execute(null);
        Scene.Settle();
        Assert.NotSame(assistant, scene.Shell.Current.Page);
    }

    [AvaloniaFact]
    public void TheLastChangesAreListedWithTheirDay()
    {
        using var scene = new Scene(clock: new SampleClock(SamplePast.Now));
        scene.ChangeFile.Save(SamplePast.Memory);
        var assistant = scene.Connect();
        scene.Ai.Reply = new AssistantReply(AssistantTopic.Changes);
        scene.Ask("the 3 last changes");
        Scene.WaitFor(scene.Shell.Past!.LookAsync());
        Assert.EndsWith("recent changes", assistant.Answer!.Headline, StringComparison.Ordinal);
        Assert.Equal(3, assistant.Answer.Rows.Count);
        Assert.All(assistant.Answer.Rows, row => Assert.NotEmpty(row.Value));
    }

    [AvaloniaFact]
    public void AnOldSecurityCheckIsDoneAgain()
    {
        var clock = new SampleClock(DateTimeOffset.UtcNow);
        using var scene = new Scene(clock: clock);
        scene.AnalyzeComponents();
        var first = scene.Shell.Components.Analysis;
        var assistant = scene.OpenAssistant();
        Scene.WaitFor(assistant.AskReadyAsync(AssistantTopic.Components));
        Assert.Same(first, scene.Shell.Components.Analysis);
        clock.Now += TimeSpan.FromHours(1);
        Scene.WaitFor(assistant.AskReadyAsync(AssistantTopic.SecurityCheck));
        Assert.NotSame(first, scene.Shell.Components.Analysis);
    }

    [AvaloniaFact]
    public void AQuestionIsLimitedInLength()
    {
        using var scene = new Scene();
        scene.Connect();
        scene.Ask(new string('a', 5000));
        Assert.Equal(AssistantViewModel.LongestQuestion, Assert.Single(scene.Ai.Asked).Length);
        Assert.False(scene.Assistant.AskCommand.CanExecute(null));
    }

    [AvaloniaFact]
    public void AnAiThatDisappearsIsAnnouncedAndTheReadyQuestionsStillWork()
    {
        using var scene = new Scene();
        var assistant = scene.Connect();
        scene.GoTo(scene.Shell.Home);
        scene.OpenAssistant(SampleAi.Closed);
        Assert.False(assistant.IsConnected);
        Assert.Contains("Ministral 3 3B is no longer available", assistant.LostText, StringComparison.Ordinal);
        Ask(scene, AssistantTopic.Memory);
        Assert.Equal(AnswerState.Ready, assistant.Answer!.State);
    }

    [AvaloniaFact]
    public void EarlierQuestionsCanBeReadAgain()
    {
        using var scene = new Scene();
        var assistant = scene.OpenAssistant();
        Ask(scene, AssistantTopic.Memory);
        Ask(scene, AssistantTopic.Startup);
        assistant.ShowQuestionsCommand.Execute(null);
        Assert.Equal(["Which programs start with Windows?", "Which 3 programs use the most RAM?"], assistant.Earlier.Select(answer => answer.Question));
        assistant.ShowEarlierCommand.Execute(assistant.Earlier[1]);
        Scene.Settle();
        Assert.Equal("Which 3 programs use the most RAM?", assistant.Answer!.Question);
    }

    [AvaloniaFact]
    public void AnAlertLeadsToItsExplanation()
    {
        using var scene = new Scene();
        scene.Shell.Home.Extras!.Explain.Execute(null);
        Scene.Settle();
        Assert.Same(scene.Assistant, scene.Shell.Current.Page);
        Assert.Equal("Your PC may slow down: memory is almost full", scene.Assistant.Answer!.Headline);
    }

    [AvaloniaFact]
    public void TheAnswerFollowsTheLanguage()
    {
        using var scene = new Scene();
        scene.OpenAssistant();
        Ask(scene, AssistantTopic.Startup);
        App.Theme.Texts.Current.Use("fr");
        Scene.Settle();
        Assert.Equal("6 programmes se lancent avec Windows", scene.Assistant.Answer!.Headline);
        Assert.Equal("Quels programmes se lancent au démarrage ?", scene.Assistant.Answer.Question.Replace('\u00a0', ' '));
    }

    [AvaloniaFact]
    public void WithoutItsServicesTheAssistantStaysHidden()
    {
        var shell = new ShellViewModel(
            new Preferences(new Core.Settings.AppSettings { HasFinishedWelcome = true }),
            new AppServices(new SamplePrograms(), new SampleDiskActions(), new SampleSounds(), new SampleIcons(), new SampleUpdates(), new SampleHardware(), SampleAnalysis.Services()));
        Assert.Null(shell.Assistant);
        Assert.Equal(6, shell.Navigation.Count);
        Assert.False(shell.Home.HasExtras);
        Assert.False(shell.Programs.HasStartup);
        Assert.False(shell.Disk.HasBin);
    }

    private static void Ask(Scene scene, AssistantTopic topic)
    {
        _ = scene.Assistant.AskReadyAsync(topic);
        Scene.Settle();
    }
}
