using Avalonia.Headless.XUnit;
using ShintView.App.ViewModels;
using ShintView.Core.Assistant;
using ShintView.Core.Disk;
using ShintView.Core.Measures;
using ShintView.Core.Programs;
using ShintView.Core.Services;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Screens;

public sealed class SubjectTests
{
    private const string Several = "Several programs match";

    [AvaloniaTheory]
    [InlineData(AssistantTopic.Memory, "how much ram does Chrome use", "Google Chrome uses 6.2 GB of RAM, out of 16 GB")]
    [InlineData(AssistantTopic.Memory, "combien de RAM prend discord ?", "Discord uses 392 MB of RAM, out of 16 GB")]
    [InlineData(AssistantTopic.Processor, "how much processor does steam use", "Steam uses 1% of the processor")]
    [InlineData(AssistantTopic.Space, "how much space does Hogwarts take", "Hogwarts Legacy takes up 58 GB on the disk")]
    [InlineData(AssistantTopic.Growth, "how much space does Hogwarts take", "Hogwarts Legacy takes up 58 GB on the disk")]
    [InlineData(AssistantTopic.Space, "how much space does Blender take", "ShintView does not know how much space Blender 4.5 takes up")]
    [InlineData(AssistantTopic.Memory, "how much ram does Blender use", "Blender 4.5 is not open")]
    [InlineData(AssistantTopic.Memory, "how much ram does Photoshop use", "Adobe Photoshop 2025 is not open")]
    [InlineData(AssistantTopic.Processor, "how much cpu does Audacity use", "Audacity is not open")]
    [InlineData(AssistantTopic.Memory, "what uses the most ram, Chrome or Discord?", "Google Chrome uses the most RAM: 6.2 GB of 16 GB")]
    [InlineData(AssistantTopic.Memory, "do my photos use windows memory", "Google Chrome uses the most RAM: 6.2 GB of 16 GB")]
    [InlineData(AssistantTopic.Space, "how much space do my photos take", "Your games take up the most space: 143 GB")]
    public void AQuestionAboutOneProgramIsAnsweredAboutThatProgram(AssistantTopic topic, string question, string headline)
    {
        using var scene = Prepare();
        Ask(scene, question, _ => new AssistantReply(topic));
        Assert.Equal(headline, Plain(scene.Assistant.Answer!.Headline));
        Assert.Null(scene.Shell.Dialog);
    }

    [AvaloniaTheory]
    [InlineData("which programs font my memory slow")]
    [InlineData("what process uses the most memory?")]
    [InlineData("quel processus prend le plus de RAM ?")]
    [InlineData("my local memory is full")]
    public void OrdinaryWordsDoNotNameAPartOfWindows(string question)
    {
        using var scene = Prepare();
        Open(
            scene,
            Program(@"C:\Windows\System32\fontdrvhost.exe", "Usermode Font Driver Host", 5),
            Program(@"C:\Windows\System32\lsass.exe", "Local Security Authority Process", 20),
            Program(@"C:\Windows\System32\svchost.exe", "Processus hôte pour les services Windows", 90),
            Program(@"C:\Windows\System32\conhost.exe", "Console Window Host", 6));
        Ask(scene, question, _ => new AssistantReply(AssistantTopic.Memory));
        Assert.Equal("Google Chrome uses the most RAM: 6.2 GB of 16 GB", Plain(scene.Assistant.Answer!.Headline));
    }

    [AvaloniaTheory]
    [InlineData("how much ram does Notepad++ use?", "Notepad++ is not open")]
    [InlineData("how much ram does Notepad use?", "Notepad uses 24 MB of RAM, out of 16 GB")]
    public void TwoCloseNamesAreNotMixedUp(string question, string headline)
    {
        using var scene = Prepare();
        Ask(scene, question, _ => new AssistantReply(AssistantTopic.Memory));
        Assert.Equal(headline, Plain(scene.Assistant.Answer!.Headline));
    }

    [AvaloniaFact]
    public void AnotherProgramThanTheOneWrittenIsNotChosenAlone()
    {
        using var scene = Prepare();
        Ask(scene, "close Discord", question => new AssistantReply(AssistantTopic.CloseProgram) { Subject = question.Subjects.First(subject => subject.Name == "Steam") });
        Assert.Null(scene.Shell.Dialog);
        Assert.Equal(["Discord", "Steam"], scene.Assistant.Answer!.Rows.Select(row => row.Name));
    }

    [AvaloniaFact]
    public void ALongListOfChoicesSaysThatItIsCut()
    {
        using var scene = Prepare();
        Open(scene, [.. Enumerable.Range(1, 12).Select(number => Program($@"C:\Tools\{number}\tool.exe", "Tool", number))]);
        Ask(scene, "close Tool", question => new AssistantReply(AssistantTopic.CloseProgram) { Subject = question.Subjects.First(subject => subject.Name == "Tool") });
        Assert.Equal(8, scene.Assistant.Answer!.Rows.Count);
        Assert.Contains("the first 8 of 12", scene.Assistant.Answer.Detail, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void AnEarlierQuestionDoesNotDisturbTheCurrentOne()
    {
        using var scene = new Scene();
        scene.Connect();
        scene.Disk.PendingScan = new TaskCompletionSource<DiskTree>();
        Ask(scene, "what takes up space?", _ => new AssistantReply(AssistantTopic.Space));
        scene.Assistant.ScanCommand.Execute(null);
        Scene.Settle();
        scene.Assistant.ShowQuestionsCommand.Execute(null);
        scene.Ai.PendingReply = new TaskCompletionSource();
        Ask(scene, "why is it slow?", _ => new AssistantReply(AssistantTopic.Slowness));
        scene.Disk.PendingScan.SetResult(SampleDisk.Build());
        Scene.Settle();
        scene.Assistant.StopThinkingCommand.Execute(null);
        Scene.Settle();
        Assert.NotEqual(AnswerState.Thinking, scene.Assistant.Answer?.State);
    }

    [AvaloniaFact]
    public void AClosedProgramIsExplainedByItsCard()
    {
        using var scene = Prepare();
        Explain(scene, "Blender 4.5");
        Assert.Equal("A 3D creation program.", scene.Assistant.Answer!.Headline);
        Assert.Contains("Blender Foundation", Assert.Single(scene.Assistant.Answer.Rows).Detail, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void AnUnknownClosedProgramShowsItsPublisherAndItsPlace()
    {
        using var scene = Prepare(Application("Paint Studio", "studio", @"C:\Program Files\Paint Studio", "Contoso Ltd"));
        Explain(scene, "Paint Studio");
        Assert.Equal("ShintView does not know this program.", scene.Assistant.Answer!.Headline);
        var row = Assert.Single(scene.Assistant.Answer.Rows);
        Assert.Contains("Contoso Ltd", row.Detail, StringComparison.Ordinal);
        Assert.Contains(@"C:\Program Files\Paint Studio", row.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain(@"C:\", $"{scene.Ai.Facts}", StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void AProgramIsUninstalledAfterTheScanWithoutAskingTheAiAgain()
    {
        using var scene = new Scene();
        scene.Connect();
        Ask(scene, "uninstall blender", _ => new AssistantReply(AssistantTopic.Uninstall));
        Assert.Equal(AnswerState.NeedsScan, scene.Assistant.Answer!.State);
        scene.Ai.AnswersNothing = true;
        scene.Assistant.ScanCommand.Execute(null);
        Scene.Settle();
        Assert.Single(scene.Ai.Asked);
        Assert.Equal("Uninstall Blender 4.5?", scene.Shell.Dialog!.Title);
        Assert.Empty(scene.Disk.Uninstalled);
    }

    [AvaloniaFact]
    public void AWrongProgramChosenBeforeTheScanIsNotKept()
    {
        using var scene = new Scene();
        scene.Connect();
        Ask(scene, "uninstall blender", question => new AssistantReply(AssistantTopic.Uninstall) { Subject = question.Subjects.First(subject => subject.Name == "Steam") });
        scene.Assistant.ScanCommand.Execute(null);
        Scene.Settle();
        Assert.Equal("Uninstall Blender 4.5?", scene.Shell.Dialog!.Title);
    }

    [AvaloniaFact]
    public void SeveralInstalledProgramsAreLeftToTheUser()
    {
        using var scene = new Scene();
        scene.Disk.MoreApplications.Add(Application("Blender 4.2", "old", @"D:\Blender", "Blender Foundation"));
        scene.Connect();
        Ask(scene, "uninstall blender", _ => new AssistantReply(AssistantTopic.Uninstall));
        scene.Assistant.ScanCommand.Execute(null);
        Scene.Settle();
        Assert.Null(scene.Shell.Dialog);
        Assert.Equal(Several, scene.Assistant.Answer!.Headline);
        Assert.Equal(["Blender 4.2", "Blender 4.5"], scene.Assistant.Answer.Rows.Select(row => row.Name).Order());
        Choose(scene, row => row.Name == "Blender 4.2");
        Assert.Equal("Uninstall Blender 4.2?", scene.Shell.Dialog!.Title);
        scene.Shell.Dialog.ConfirmCommand.Execute(null);
        Scene.Settle();
        Assert.Equal(["old"], scene.Disk.Uninstalled);
    }

    [AvaloniaFact]
    public void AMissingProgramIsNotReplacedByAnother()
    {
        using var scene = new Scene();
        scene.Connect();
        Ask(scene, "uninstall frobnicator", question => new AssistantReply(AssistantTopic.Uninstall) { Subject = question.Subjects[0] });
        scene.Assistant.ScanCommand.Execute(null);
        Scene.Settle();
        Assert.Null(scene.Shell.Dialog);
        Assert.Null(scene.Assistant.Answer!.MainAction);
    }

    [AvaloniaFact]
    public void TwoStartupProgramsWithTheSameNameAreBothKept()
    {
        using var scene = Prepare();
        AddUpdaters(scene);
        Ask(scene, "stop Updater at startup", question => new AssistantReply(AssistantTopic.StartupOff) { Subject = question.Subjects.Last(subject => subject.Name == "Updater") });
        Assert.Equal(["first", "second"], scene.Ai.Subjects.Where(subject => subject.Name == "Updater").Select(subject => subject.Startup!.Id));
        Assert.Null(scene.Shell.Dialog);
        Assert.Equal(Several, scene.Assistant.Answer!.Headline);
        Assert.Contains(scene.Assistant.Answer.Rows, row => row.Detail == @"Contoso, C:\Program Files\Contoso");
        Assert.Contains(scene.Assistant.Answer.Rows, row => row.Detail == @"Fabrikam, D:\Fabrikam");
        Assert.All(scene.Startup.Entries.Where(entry => entry.Name == "Updater"), entry => Assert.True(entry.IsEnabled));

        Choose(scene, row => row.Detail!.StartsWith("Fabrikam", StringComparison.Ordinal));
        Assert.Contains(scene.Shell.Dialog!.Facts, fact => fact.Value == "Fabrikam");
        scene.Shell.Dialog.ConfirmCommand.Execute(null);
        Scene.Settle();
        Assert.True(scene.Startup.Entries.Single(entry => entry.Id == "first").IsEnabled);
        Assert.False(scene.Startup.Entries.Single(entry => entry.Id == "second").IsEnabled);
    }

    [AvaloniaFact]
    public void TwoOpenProgramsWithTheSameNameAreBothKept()
    {
        using var scene = Prepare();
        Open(scene, Program(@"C:\One\tool.exe", "Tool", 100), Program(@"C:\Two\tool.exe", "Tool", 200));
        Ask(scene, "close Tool", question => new AssistantReply(AssistantTopic.CloseProgram) { Subject = question.Subjects.First(subject => subject.Name == "Tool") });
        Assert.Null(scene.Shell.Dialog);
        Assert.Equal(2, scene.Assistant.Answer!.Rows.Count);
        Choose(scene, row => row.Detail!.Contains(@"C:\Two", StringComparison.Ordinal));
        Assert.Equal("Close Tool?", scene.Shell.Dialog!.Title);
        scene.Shell.Dialog.ConfirmCommand.Execute(null);
        Scene.Settle();
        Assert.Equal([@"C:\Two\tool.exe"], scene.Programs.Asked);
    }

    [AvaloniaFact]
    public void AChoiceSurvivesAnotherLanguage()
    {
        using var scene = Prepare();
        AddUpdaters(scene);
        Ask(scene, "stop Updater at startup", question => new AssistantReply(AssistantTopic.StartupOff) { Subject = question.Subjects.Last(subject => subject.Name == "Updater") });
        App.Theme.Texts.Current.Use("fr");
        Scene.Settle();
        Assert.Equal("Plusieurs programmes correspondent", scene.Assistant.Answer!.Headline);
        Assert.Equal(2, scene.Assistant.Answer.Rows.Count);
        Assert.Null(scene.Shell.Dialog);
    }

    private static void AddUpdaters(Scene scene)
    {
        scene.Startup.Entries.Add(new StartupEntry("first", "Updater", "Contoso", true) { ProgramId = @"C:\Program Files\Contoso\update.exe" });
        scene.Startup.Entries.Add(new StartupEntry("second", "Updater", "Fabrikam", true) { ProgramId = @"D:\Fabrikam\update.exe" });
    }

    private static Scene Prepare(params FoundItem[] applications)
    {
        var scene = new Scene();
        scene.Disk.MoreApplications.AddRange(applications);
        scene.ScanDisk();
        scene.Connect();
        return scene;
    }

    private static void Open(Scene scene, params ProgramUsage[] programs) =>
        scene.Shell.Home.Show(scene.State.Snapshot, scene.State.Verdict, [.. scene.State.Programs, .. programs], SamplePc.LastHour(scene.State));

    private static void Explain(Scene scene, string name) => Ask(scene, "what is it?", question =>
        new AssistantReply(AssistantTopic.Explain) { Subject = question.Subjects.Single(subject => subject.Name == name) });

    private static void Ask(Scene scene, string question, Func<AiQuestion, AssistantReply> decide)
    {
        scene.Ai.Decide = decide;
        scene.Ask(question);
    }

    private static void Choose(Scene scene, Func<AnswerRow, bool> isWanted)
    {
        var row = scene.Assistant.Answer!.Rows.Single(isWanted);
        row.Open!.Execute(row.Target);
        Scene.Settle();
    }

    private static ProgramUsage Program(string id, string name, long megabytes) =>
        new(id, name, ProgramLock.None, [new ProcessUsage(name, 1, megabytes << 20, 0)]);

    private static FoundItem Application(string name, string id, string folder, string publisher) =>
        new(name, folder, 0, null, FileCategory.Applications) { ApplicationId = id, Publisher = publisher };

    private static string Plain(string text) => text.Replace('\u00a0', ' ').Replace('\u202f', ' ');
}
