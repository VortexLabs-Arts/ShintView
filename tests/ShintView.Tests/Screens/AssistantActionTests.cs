using Avalonia.Headless.XUnit;
using ShintView.App.ViewModels;
using ShintView.Core.Alerts;
using ShintView.Core.Assistant;
using ShintView.Core.Disk;
using ShintView.Core.Measures;
using ShintView.Core.Programs;
using ShintView.Core.Services;
using ShintView.Core.Settings;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Screens;

public sealed class AssistantActionTests
{
    [AvaloniaTheory]
    [InlineData(AssistantTopic.PastSlowness)]
    [InlineData(AssistantTopic.Explain)]
    [InlineData(AssistantTopic.Files)]
    [InlineData(AssistantTopic.Bin)]
    [InlineData(AssistantTopic.Scan)]
    public void AQuestionThatChangesNothingNeedsNoConfirmation(AssistantTopic topic)
    {
        using var scene = Ask(new AssistantReply(topic) { Subject = About("Discord", "discord"), Files = new FileSearch(FileCategory.Videos, IsOld: false, null) });
        Assert.Null(scene.Shell.Dialog);
        Assert.Equal(AnswerState.Ready, scene.Assistant.Answer!.State);
        Assert.NotEmpty(scene.Assistant.Answer.Headline);
        Assert.Null(scene.Assistant.Answer.MainAction);
        Assert.Empty(scene.Assistant.Journal);
        Assert.Empty(scene.Disk.Recycled);
    }

    [AvaloniaFact]
    public void AProgramIsExplainedByItsCard()
    {
        using var scene = Ask(new AssistantReply(AssistantTopic.Explain) { Subject = About("Discord", "discord") });
        Assert.StartsWith("An app to talk and write with friends", scene.Assistant.Answer!.Headline, StringComparison.Ordinal);
        Assert.Equal("Discord Inc.", Assert.Single(scene.Assistant.Answer.Rows).Detail);
    }

    [AvaloniaFact]
    public void TheBinIsMeasuredAndOpenedButNeverEmptied()
    {
        using var scene = Ask(new AssistantReply(AssistantTopic.Bin));
        Assert.Equal("Recycle Bin: 2.4\u00a0GB", scene.Assistant.Answer!.Headline);
        Assert.Contains("never empties it", scene.Assistant.Answer.Detail, StringComparison.Ordinal);
        scene.Assistant.Answer.Action!.Command.Execute(null);
        Assert.Equal(1, scene.Bin.Opened);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheUninstallerOpensOnlyAfterTheButton(bool isAccepted)
    {
        using var scene = Ask(new AssistantReply(AssistantTopic.Uninstall) { Subject = new AiSubject("Blender 4.5") { ApplicationId = "Blender 4.5" } });
        Assert.Empty(scene.Disk.Uninstalled);
        Assert.Contains(scene.Shell.Dialog!.Facts, fact => fact.Value == @"C:\Program Files\Blender");
        Answer(scene, isAccepted);
        Assert.Equal(isAccepted ? ["Blender 4.5"] : [], scene.Disk.Uninstalled);
        Assert.Equal(isAccepted ? 1 : 0, scene.Assistant.Journal.Count);
    }

    [AvaloniaTheory]
    [InlineData("steam", AssistantTopic.StartupOff, true, false)]
    [InlineData("steam", AssistantTopic.StartupOff, false, true)]
    [InlineData("spotify", AssistantTopic.StartupOn, true, true)]
    [InlineData("spotify", AssistantTopic.StartupOn, false, false)]
    public void AStartupProgramChangesOnlyAfterTheButton(string id, AssistantTopic topic, bool isAccepted, bool isOnAfter)
    {
        using var scene = Prepare();
        var entry = scene.Startup.Entries.Single(other => other.Id == id);
        Ask(scene, new AssistantReply(topic) { Subject = new AiSubject(entry.Name) { Startup = entry } });
        Assert.Equal(entry, scene.Startup.Entries.Single(other => other.Id == id));
        Answer(scene, isAccepted);
        Assert.Equal(isOnAfter, scene.Startup.Entries.Single(other => other.Id == id).IsEnabled);
    }

    [AvaloniaFact]
    public void AStartupProgramOfWindowsOnlyLeadsToTheSettings()
    {
        using var scene = Prepare();
        var entry = new StartupEntry("everyone", "Printer helper", "Contoso", true) { IsManagedByWindows = true };
        scene.Startup.Entries.Add(entry);
        Ask(scene, new AssistantReply(AssistantTopic.StartupOff) { Subject = new AiSubject(entry.Name) { Startup = entry } });
        Assert.Null(scene.Shell.Dialog);
        Assert.Equal(0, scene.Startup.SettingsOpened);
        Assert.True(scene.Startup.Entries.Single(other => other.Id == entry.Id).IsEnabled);
        Assert.Equal("Open Settings", scene.Assistant.Answer!.MainAction!.Text);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ASettingChangesOnlyAfterTheButton(bool isAccepted)
    {
        using var scene = Prepare();
        scene.Shell.Preferences.Appearance = Appearance.Dark;
        Ask(scene, new AssistantReply(AssistantTopic.Setting) { Setting = AiSetting.Light });
        Assert.Equal(Appearance.Dark, scene.Shell.Preferences.Appearance);
        Answer(scene, isAccepted);
        Assert.Equal(isAccepted ? Appearance.Light : Appearance.Dark, scene.Shell.Preferences.Appearance);
    }

    [AvaloniaFact]
    public void SoundsAreCutUntilTheUserPutsThemBack()
    {
        using var scene = Ask(new AssistantReply(AssistantTopic.Setting) { Setting = AiSetting.SoundsOff });
        Answer(scene, isAccepted: true);
        Assert.Equal(Quiet.Always, scene.Shell.Preferences.Quiet);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReadingEverythingNeedsTheButton(bool isAccepted)
    {
        using var scene = Prepare();
        var before = scene.Disk.ScannedRoots.Count;
        Ask(scene, new AssistantReply(AssistantTopic.ReadEverything));
        Assert.Equal(before, scene.Disk.ScannedRoots.Count);
        Answer(scene, isAccepted);
        Assert.Equal(before + (isAccepted ? 1 : 0), scene.Disk.ScannedRoots.Count);
        Assert.Equal(AnswerState.Ready, scene.Assistant.Answer!.State);
    }

    [AvaloniaFact]
    public void TheAiReceivesNamesOfProgramsAndNothingElse()
    {
        using var scene = Ask(new AssistantReply(AssistantTopic.OffTopic));
        Assert.Contains(scene.Ai.Subjects, subject => subject is { Name: "Steam", ProgramId: "steam", Startup.Id: "steam" });
        Assert.Contains(scene.Ai.Subjects, subject => subject.ApplicationId is not null);
        Assert.DoesNotContain(scene.Ai.Subjects, subject => subject.Name.Contains('\\', StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public void AProgramClosedInTheMeantimeIsNotAskedToClose()
    {
        using var scene = Ask(new AssistantReply(AssistantTopic.CloseProgram) { Subject = About("Discord", "discord") });
        var reading = scene.State;
        var left = reading.Programs.Where(program => program.Id != "discord").ToArray();
        scene.Shell.Home.Show(reading.Snapshot, reading.Verdict, left, SamplePc.LastHour(reading));
        Answer(scene, isAccepted: true);
        Assert.Empty(scene.Programs.Asked);
        Assert.Equal("ShintView could not find this item. Nothing was done.", scene.Assistant.Answer!.Headline);
    }

    [AvaloniaTheory]
    [InlineData(AssistantTopic.Startup)]
    [InlineData(AssistantTopic.StartupOff)]
    public void AnUnreadStartupIsNotAnEmptyOne(AssistantTopic topic)
    {
        using var scene = Prepare();
        var entry = scene.Startup.Entries[0];
        scene.Startup.IsUnreadable = true;
        Ask(scene, new AssistantReply(topic) { Subject = new AiSubject(entry.Name) { Startup = entry } });
        Assert.Equal("The list could not be read", scene.Assistant.Answer!.Headline);
        Assert.Null(scene.Shell.Dialog);
    }

    [AvaloniaFact]
    public void AChangeThatCannotBeCheckedIsNotCalledARefusal()
    {
        using var scene = Prepare();
        var entry = scene.Startup.Entries[0];
        Ask(scene, new AssistantReply(AssistantTopic.StartupOff) { Subject = new AiSubject(entry.Name) { Startup = entry } });
        scene.Startup.IsUnreadable = true;
        Answer(scene, isAccepted: true);
        Assert.Equal("ShintView could not check", scene.Shell.Dialog!.Title);
        Assert.Empty(scene.Assistant.Journal);
    }

    [AvaloniaFact]
    public void AProgramThatIsNotSeenIsNotCalledClosed()
    {
        using var scene = Ask(new AssistantReply(AssistantTopic.CloseProgram) { Subject = new AiSubject("Blender 4.5") { ApplicationId = "Blender 4.5" } });
        Assert.Equal("ShintView does not see Blender 4.5 among the open programs", scene.Assistant.Answer!.Headline);
        Assert.Null(scene.Shell.Dialog);
    }

    [AvaloniaFact]
    public void AnOpenProgramIsLinkedToTheFolderItWasInstalledIn()
    {
        using var scene = Prepare();
        ProgramUsage[] programs =
        [
            new(@"C:\Program Files\Blender\blender-launcher.exe", "Launcher", ProgramLock.None, []),
            new(@"C:\Program Files\Other\other.exe", "Other", ProgramLock.None, []),
        ];
        scene.Shell.Home.Show(scene.State.Snapshot, scene.State.Verdict, programs, SamplePc.LastHour(scene.State));
        Ask(scene, new AssistantReply(AssistantTopic.OffTopic));
        Assert.Equal("Blender 4.5", scene.Ai.Subjects.Single(subject => subject.Name == "Launcher").ApplicationId);
        Assert.Null(scene.Ai.Subjects.Single(subject => subject.Name == "Other").ApplicationId);
    }

    [AvaloniaFact]
    public void AQuestionDoesNotOpenOverAnotherPage()
    {
        using var scene = Prepare();
        scene.Ai.PendingReply = new TaskCompletionSource();
        Ask(scene, new AssistantReply(AssistantTopic.CloseProgram) { Subject = About("Discord", "discord") });
        scene.GoTo(scene.Shell.Disk);
        scene.Ai.PendingReply.SetResult();
        Scene.Settle();
        Assert.Null(scene.Shell.Dialog);
        Assert.Equal("Close Discord", scene.Assistant.Answer!.MainAction!.Text);
    }

    [AvaloniaFact]
    public void TheAiNeverReceivesThePlaceOfAFile()
    {
        using var scene = Ask(new AssistantReply(AssistantTopic.Files) { Files = new FileSearch(FileCategory.Videos, IsOld: false, null) });
        Assert.NotEmpty(scene.Ai.Facts!.Rows);
        Assert.DoesNotContain("Camille", $"{scene.Ai.Facts}", StringComparison.Ordinal);
        Assert.Contains(scene.Assistant.Answer!.Rows, row => row.Detail!.Contains("Camille", StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public void ASoftwareAccidentDoesNotFreezeThePage()
    {
        using var scene = Prepare();
        scene.Ai.PendingReply = new TaskCompletionSource();
        Ask(scene, new AssistantReply(AssistantTopic.Memory));
        scene.Ai.PendingReply.SetCanceled(TestContext.Current.CancellationToken);
        Scene.Settle();
        Assert.False(scene.Assistant.Answer is { State: AnswerState.Thinking });
    }

    [AvaloniaFact]
    public void TheAiComesBackByItselfNextTime()
    {
        using var scene = new Scene();
        scene.Shell.Preferences.ChosenAi = new ChosenAi(AiSoftware.Ollama, SampleAi.Ministral.Id, "Ministral 3 3B");
        var assistant = scene.OpenAssistant(SampleAi.Loaded);
        Assert.True(assistant.IsConnected);
        Assert.Null(assistant.Lost);
    }

    private static AiSubject About(string name, string program) => new(name) { ProgramId = program };

    private static Scene Prepare()
    {
        var scene = new Scene();
        scene.ScanDisk();
        scene.Connect();
        return scene;
    }

    private static Scene Ask(AssistantReply reply)
    {
        var scene = Prepare();
        Ask(scene, reply);
        return scene;
    }

    private static void Ask(Scene scene, AssistantReply reply)
    {
        scene.Ai.Reply = reply;
        scene.Ask("a question");
    }

    private static void Answer(Scene scene, bool isAccepted)
    {
        Assert.True(scene.Shell.Dialog!.IsFromAssistant);
        (isAccepted ? scene.Shell.Dialog.ConfirmCommand : scene.Shell.Dialog.CancelCommand).Execute(null);
        Scene.Settle();
    }
}
