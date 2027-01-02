using Avalonia.Headless.XUnit;
using ShintView.App.Theme;
using ShintView.App.ViewModels;
using ShintView.Core.Assistant;
using ShintView.Core.Hardware;
using ShintView.Core.Languages;
using ShintView.Core.Settings;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Screens;

public sealed class SeveralRequestsTests
{
    private const string Exact = "donne-moi le modèle et la marque de mon CPU, et fais-moi après une liste de mes composants";

    [AvaloniaFact]
    public void TheReportedQuestionGetsItsTwoAnswersInOrder()
    {
        using var scene = Prepare();
        scene.Ask(Exact);
        var answer = scene.Assistant.Answer!;
        Assert.Equal(Exact, answer.Title);
        Assert.Equal(2, scene.Ai.Asked.Count);
        var parts = answer.Parts.ToArray();
        Assert.Equal(["Donne-moi le modèle et la marque de mon CPU", "Fais-moi après une liste de mes composants"], parts.Select(part => part.PartTitle));
        Assert.All(parts, part => Assert.Equal(AnswerState.Ready, part.State));
        var processor = (ProcessorPart)scene.Hardware.Pc.Parts.Single(part => part is ProcessorPart);
        Assert.Equal($"Processeur\u00a0: {processor.Name}", parts[0].Headline);
        Assert.Contains(parts[0].Rows, row => row.Name == "Marque" && row.Value == processor.Maker);
        Assert.Contains(parts[0].Rows, row => row.Name == "Modèle" && row.Value == processor.Model);
        Assert.DoesNotContain(parts[0].Rows, row => row.Name == "Carte graphique");
        Assert.Equal("Voici les composants de votre PC", parts[1].Headline);
        Assert.True(parts[1].Rows.Count >= 8);
    }

    [AvaloniaFact]
    public void AnImpossiblePartIsNamedAndTheOthersAreAnswered()
    {
        using var scene = Prepare();
        scene.Ask("donne moi mon cpu, raconte moi une blague et dis moi combien de place il me reste");
        Assert.Equal(
            [AssistantTopic.Components, AssistantTopic.OffTopic, AssistantTopic.FreeSpace], scene.Assistant.Answer!.Parts.Select(part => part.Reply!.Topic));
        Assert.Equal("ShintView ne sait pas répondre à cette partie", scene.Assistant.Answer.Next[0].Headline);
        Assert.Equal("Raconte moi une blague", scene.Assistant.Answer.Next[0].PartTitle);
        Assert.NotEmpty(scene.Assistant.Answer.Next[1].Rows);
    }

    [AvaloniaFact]
    public void OnlyThreeRequestsAreAnsweredAndTheRestIsSaid()
    {
        using var scene = Prepare();
        scene.Ask("donne moi mon cpu, dis moi combien de place il me reste, montre la corbeille, montre mes doublons");
        var answer = scene.Assistant.Answer!;
        Assert.Equal(3, answer.Parts.Count());
        Assert.True(answer.HasLeft);
        Assert.EndsWith("montre mes doublons", answer.LeftText, StringComparison.Ordinal);
    }

    [AvaloniaTheory]
    [InlineData("ferme Steam et ferme Discord, puis dis moi combien de place il me reste")]
    [InlineData("ferme Steam et désinstalle Discord, puis dis moi combien de place il me reste")]
    public void OnlyTheFirstActionIsOfferedAndStillAsks(string question)
    {
        using var scene = Prepare();
        scene.Ai.Decide = asked => new AssistantReply(
            asked.Text.StartsWith("ferme", StringComparison.Ordinal) ? AssistantTopic.CloseProgram
                : asked.Text.StartsWith("dés", StringComparison.Ordinal) ? AssistantTopic.Uninstall : AssistantTopic.FreeSpace)
        {
            Subject = asked.Subjects.FirstOrDefault(subject => asked.Text.Contains(subject.Name, StringComparison.Ordinal)),
        };
        scene.Ask(question);
        var parts = scene.Assistant.Answer!.Parts.ToArray();
        Assert.NotNull(parts[0].MainAction);
        Assert.Equal("Une seule action par question", parts[1].Headline);
        Assert.Null(parts[1].MainAction);
        Assert.NotEmpty(parts[2].Rows);
        Assert.Contains("Steam", scene.Shell.Dialog!.Title, StringComparison.Ordinal);
        Assert.Empty(scene.Programs.Asked);
        scene.Shell.Dialog.CancelCommand.Execute(null);
        Scene.Settle();
        Assert.Null(scene.Shell.Dialog);
        Assert.Empty(scene.Programs.Asked);
        Texts.Current.Use(Localizer.English);
        Scene.Settle();
        Assert.Equal("Only one action per question", parts[1].Headline);
        Assert.Null(scene.Shell.Dialog);
    }

    [AvaloniaFact]
    public void StoppingKeepsWhatIsReady()
    {
        using var scene = Prepare();
        scene.Ai.Decide = asked =>
        {
            scene.Ai.PendingReply = new TaskCompletionSource();
            return new AssistantReply(AssistantTopic.FreeSpace);
        };
        scene.Ask("dis moi combien de place il me reste, puis donne moi mon cpu, et montre mes doublons");
        Assert.True(scene.Assistant.Answer!.Next[0].IsThinking);
        scene.Assistant.StopThinkingCommand.Execute(null);
        Scene.Settle();
        Assert.Equal(AnswerState.Ready, Assert.Single(scene.Assistant.Answer!.Parts).State);
        Assert.Equal(AssistantScreen.Answer, scene.Assistant.Screen);
    }

    [AvaloniaFact]
    public void OneScanAnswersEveryPartThatNeedsIt()
    {
        using var scene = Prepare(isScanned: false);
        scene.Ai.Decide = asked => new AssistantReply(asked.Text.Contains("doublons", StringComparison.Ordinal) ? AssistantTopic.Duplicates : AssistantTopic.Growth);
        scene.Ask("montre mes doublons et dis moi quel dossier a grossi");
        Assert.All(scene.Assistant.Answer!.Parts, part => Assert.Equal(AnswerState.NeedsScan, part.State));
        scene.Assistant.ScanCommand.Execute(scene.Assistant.Answer.Next[0]);
        Scene.Settle();
        Scene.WaitFor(scene.Assistant.ScanCommand.ExecutionTask!);
        Assert.All(scene.Assistant.Answer.Parts, part => Assert.Equal(AnswerState.Ready, part.State));
    }

    [AvaloniaFact]
    public void AnEarlierAnswerComesBackWhole()
    {
        using var scene = Prepare();
        scene.Ask(Exact);
        var whole = scene.Assistant.Answer!;
        scene.Ask("dis moi combien de place il me reste");
        Assert.Equal(Exact, Assert.Single(scene.Assistant.Earlier).ToString());
        scene.Assistant.ShowEarlierCommand.Execute(whole);
        Scene.Settle();
        Assert.Same(whole, scene.Assistant.Answer);
        Assert.Equal(2, whole.Parts.Count());
        Assert.Equal(3, scene.Ai.Asked.Count);
    }

    [AvaloniaTheory]
    [InlineData("quelle est la marque de ma ram ?", "Mémoire", "Marque")]
    [InlineData("c'est quoi la version du bios", "BIOS", "Version du BIOS")]
    [InlineData("quelle carte graphique j'ai", "Carte graphique", "Marque de la puce")]
    [InlineData("est-ce que mes pilotes vont bien", "Appareils", "Version du pilote")]
    [InlineData("santé de mes disques", "Disques", "Santé")]
    public void AQuestionAboutOnePartGetsOnlyThisPart(string question, string headline, string fact)
    {
        using var scene = Prepare();
        scene.Ask(question);
        var answer = scene.Assistant.Answer!;
        Assert.StartsWith(headline, answer.Headline, StringComparison.Ordinal);
        Assert.Contains(answer.Rows, row => row.Name == fact || row.Text?.Contains($"{fact}\u00a0:", StringComparison.Ordinal) == true);
        Assert.Null(answer.Sheet);
    }

    [AvaloniaFact]
    public void ThePowerSupplyIsOnlyWhatTheUserWrote()
    {
        using var scene = Prepare();
        scene.Ask("quelle est la marque de mon alimentation ?");
        Assert.Contains("ne peut pas la reconnaître", scene.Assistant.Answer!.Headline, StringComparison.Ordinal);
        scene.Shell.Preferences.PowerSupply = PowerSupplyNote.From("Corsair RM750x", "750");
        scene.Ask("quelle est la marque de mon alimentation ?");
        Assert.Contains("Corsair RM750x, 750\u00a0W (ajouté par vous)", scene.Assistant.Answer!.Headline, StringComparison.Ordinal);
        scene.Ask("la liste de mes composants");
        Assert.Contains(scene.Assistant.Answer!.Rows, row => row.Text?.Contains("ajouté par vous", StringComparison.Ordinal) == true);
    }

    [AvaloniaTheory]
    [InlineData("quels logiciels sont installés", "applications installées")]
    [InlineData("est-ce que Blender est installé ?", "Blender 4.5")]
    [InlineData("est-ce que Firefox est installé ?", "Firefox n'est pas dans la liste")]
    [InlineData("quelle ia me répond ?", "Ministral 3 3B vous répond")]
    public void WhatIsInstalledAndTheAiAreKnown(string question, string headline)
    {
        using var scene = Prepare(isScanned: false);
        scene.Ask(question);
        Assert.Equal(AnswerState.Ready, scene.Assistant.Answer!.State);
        Assert.Contains(headline, scene.Assistant.Answer.Headline, StringComparison.Ordinal);
        Assert.Null(scene.Assistant.Answer.MainAction);
        Assert.NotNull(scene.Assistant.Answer.Action);
    }

    private static Scene Prepare(bool isScanned = true)
    {
        var scene = new Scene(language: Localizer.French);
        if (isScanned)
        {
            scene.ScanDisk();
        }

        scene.Connect();
        scene.Ai.Decide = asked => new AssistantReply(QuestionWords.ClearTopicOf(asked.Text) ?? AssistantTopic.OffTopic);
        return scene;
    }
}
