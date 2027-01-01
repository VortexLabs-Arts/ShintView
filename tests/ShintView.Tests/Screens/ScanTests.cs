using Avalonia.Headless.XUnit;
using ShintView.App.Theme;
using ShintView.App.ViewModels;
using ShintView.Core.Assistant;
using ShintView.Core.Disk;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Screens;

public sealed class ScanTests
{
    private const string AlreadyRunning = "The disk is already being analyzed";

    [AvaloniaFact]
    public void ASecondScanIsAnnouncedAndTheFirstGoesOn()
    {
        using var scene = Start();
        ReadProtected(scene);
        Assert.Equal(AlreadyRunning, scene.Shell.Dialog!.Title);
        Answer(scene, isAccepted: false);
        Assert.Equal([false], scene.Disk.Scans);
        Assert.Equal(PageState.Loading, scene.Shell.Disk.State);

        scene.Disk.PendingScan!.SetResult(SampleDisk.Build());
        Scene.Settle();
        Assert.Equal(PageState.Ready, scene.Shell.Disk.State);
        Assert.False(scene.Shell.Disk.HasReadProtected);
    }

    [AvaloniaFact]
    public void TheSecondScanWaitsForTheRealEndOfTheFirst()
    {
        using var scene = Start();
        scene.Disk.PendingEnd = new TaskCompletionSource();
        ReadProtected(scene);
        Answer(scene, isAccepted: true);
        Assert.Equal([false], scene.Disk.Scans);

        scene.Disk.PendingScan = null;
        scene.Disk.PendingEnd.SetResult();
        Scene.Settle();
        Assert.Equal([false, true], scene.Disk.Scans);
        Assert.Equal(1, scene.Disk.MostScansAtOnce);
        Assert.True(scene.Shell.Disk.HasReadProtected);
    }

    [AvaloniaFact]
    public void StopAlwaysStopsTheScanThatRuns()
    {
        using var scene = Start();
        ReadProtected(scene);
        Answer(scene, isAccepted: true);
        Assert.Equal([false, true], scene.Disk.Scans);
        Assert.Equal(PageState.Loading, scene.Shell.Disk.State);
        scene.Shell.Disk.StopCommand.Execute(null);
        Scene.Settle();
        Assert.Equal(0, scene.Disk.ScansNow);
        Assert.Equal(PageState.Empty, scene.Shell.Disk.State);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void StoppingWhileTheNextScanWaitsStartsNothing(bool isWindowClosed)
    {
        using var scene = Start();
        scene.Disk.PendingEnd = new TaskCompletionSource();
        ReadProtected(scene);
        Answer(scene, isAccepted: true);
        if (isWindowClosed)
        {
            scene.Shell.Disk.Release();
        }
        else
        {
            scene.Shell.Disk.StopCommand.Execute(null);
        }

        scene.Disk.PendingEnd.SetResult();
        Scene.Settle();
        Assert.Equal([false], scene.Disk.Scans);
        Assert.Null(scene.Shell.Disk.Tree);
        Assert.Equal(PageState.Empty, scene.Shell.Disk.State);
    }

    [AvaloniaFact]
    public void TheAssistantCannotStartASecondScan()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        scene.Connect();
        scene.Disk.PendingScan = new TaskCompletionSource<DiskTree>();
        scene.Shell.Disk.AnalyzeCommand.Execute(null);
        scene.Ai.Reply = new AssistantReply(AssistantTopic.ReadEverything);
        scene.Ask("read everything");
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
        Assert.Equal(AlreadyRunning, scene.Shell.Dialog!.Title);
        Assert.True(scene.Shell.Dialog.IsFromAssistant);
        Answer(scene, isAccepted: false);
        Assert.Equal([false, false], scene.Disk.Scans);
        Assert.Empty(scene.Assistant.Journal);
        Assert.Equal(AnswerState.Ready, scene.Assistant.Answer!.State);
    }

    [AvaloniaFact]
    public void TheAssistantFollowsTheScanThatRuns()
    {
        using var scene = Start();
        var assistant = scene.OpenAssistant();
        _ = assistant.AskReadyAsync(AssistantTopic.Space);
        Scene.Settle();
        assistant.ScanCommand.Execute(null);
        Scene.Settle();
        Assert.Equal(AnswerState.Scanning, assistant.Answer!.State);
        Assert.Equal([false], scene.Disk.Scans);

        scene.Disk.PendingScan!.SetResult(SampleDisk.Build());
        Scene.Settle();
        Assert.Equal(AnswerState.Ready, assistant.Answer.State);
        Assert.Equal([false], scene.Disk.Scans);
    }

    [AvaloniaFact]
    public void AStoppedCompleteReadingIsNotCalledDone()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        ReadProtected(scene);
        Assert.True(scene.Shell.Disk.HasReadProtected);
        scene.Connect();
        scene.Disk.PendingScan = new TaskCompletionSource<DiskTree>();
        scene.Ai.Reply = new AssistantReply(AssistantTopic.ReadEverything);
        scene.Ask("read everything");
        Answer(scene, isAccepted: true);
        scene.Assistant.StopScanCommand.Execute(null);
        Scene.Settle();
        Assert.Empty(scene.Assistant.Journal);
        Assert.NotNull(scene.Assistant.Answer!.MainAction);
    }

    [AvaloniaFact]
    public void AFailedReadingLeavesTheNextScanAlone()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        scene.Disk.CanReadProtected = false;
        ReadProtected(scene);
        Assert.Equal("The protected folders could not be read", scene.Shell.Dialog!.Title);
        scene.Disk.PendingScan = new TaskCompletionSource<DiskTree>();
        scene.Shell.Disk.AnalyzeCommand.Execute(null);
        Scene.Settle();
        Answer(scene, isAccepted: false);
        scene.Shell.Disk.StopCommand.Execute(null);
        Scene.Settle();
        Assert.Equal(0, scene.Disk.ScansNow);
        Assert.Equal(PageState.Ready, scene.Shell.Disk.State);
    }

    [AvaloniaFact]
    public void TheFastScanIsOfferedBeforeTheFirstOne()
    {
        using var scene = new Scene();
        var disk = scene.Shell.Disk;
        scene.GoTo(disk);
        Assert.True(disk.OffersFastScan);
        Assert.False(disk.IsAnalyzeMain);
        disk.AnalyzeFastCommand.Execute(null);
        Scene.Settle();
        Assert.Null(scene.Shell.Dialog);
        Assert.Equal([true], scene.Disk.Scans);
        Assert.True(disk.HasReadProtected);
        Assert.False(disk.OffersFastScan);
        disk.AnalyzeCommand.Execute(null);
        Scene.Settle();
        Assert.Equal([true, true], scene.Disk.Scans);
    }

    [AvaloniaFact]
    public void ADiskThatIsNotNtfsHasNoFastScan()
    {
        using var scene = new Scene(disk: new SampleDiskActions(SampleDisk.Main with { IsNtfs = false }));
        scene.GoTo(scene.Shell.Disk);
        Assert.False(scene.Shell.Disk.OffersFastScan);
        Assert.True(scene.Shell.Disk.IsAnalyzeMain);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void SayingNoToWindowsStartsTheNormalScan(bool isRefused)
    {
        using var scene = new Scene();
        scene.Disk.CanReadProtected = false;
        scene.Disk.RefusesRights = isRefused;
        scene.GoTo(scene.Shell.Disk);
        scene.Shell.Disk.AnalyzeFastCommand.Execute(null);
        Scene.Settle();
        Assert.Equal([true, false], scene.Disk.Scans);
        Assert.Equal(PageState.Ready, scene.Shell.Disk.State);
        Assert.False(scene.Shell.Disk.HasReadProtected);
        Assert.Null(scene.Shell.Dialog);
    }

    [AvaloniaFact]
    public void StoppingTheFastScanDoesNotStartTheNormalOne()
    {
        using var scene = new Scene();
        scene.Disk.PendingScan = new TaskCompletionSource<DiskTree>();
        scene.GoTo(scene.Shell.Disk);
        scene.Shell.Disk.AnalyzeFastCommand.Execute(null);
        Scene.Settle();
        scene.Shell.Disk.StopCommand.Execute(null);
        Scene.Settle();
        Assert.Equal([true], scene.Disk.Scans);
        Assert.Equal(PageState.Empty, scene.Shell.Disk.State);
    }

    [AvaloniaFact]
    public void TheElapsedTimeMovesEvenWhenNoFileIsRead()
    {
        Texts.Current.Use("en");
        var watch = new SampleWatch();
        var actions = new SampleDiskActions { PendingScan = new() };
        var disk = new DiskViewModel(actions, _ => Task.FromResult(true), watch);
        disk.AnalyzeCommand.Execute(null);
        Scene.Settle();
        Assert.Equal("Time elapsed: 0:00", disk.ElapsedText);
        var shown = new List<string>();
        disk.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(disk.ElapsedText))
            {
                shown.Add(disk.ElapsedText);
            }
        };
        watch.Advance(TimeSpan.FromSeconds(65));
        Scene.Settle();
        watch.Advance(TimeSpan.FromHours(1));
        Scene.Settle();
        Assert.Equal(["Time elapsed: 1:05", "Time elapsed: 1:01:05"], shown);
        actions.PendingScan.SetResult(SampleDisk.Build());
        Scene.Settle();
        watch.Advance(TimeSpan.FromSeconds(5));
        Scene.Settle();
        Assert.Equal(2, shown.Count);
        Assert.True(disk.IsReady);
    }

    [AvaloniaFact]
    public void TheOtherPagesCanBeUsedDuringAScan()
    {
        using var scene = Start();
        scene.GoTo(scene.Shell.Programs);
        Assert.Equal(PageState.Ready, scene.Shell.Programs.State);
        scene.Disk.PendingScan!.SetResult(SampleDisk.Build());
        Scene.Settle();
        Assert.Equal(PageState.Ready, scene.Shell.Disk.State);
    }

    private static Scene Start()
    {
        var scene = new Scene();
        scene.Disk.PendingScan = new TaskCompletionSource<DiskTree>();
        scene.ScanDisk();
        Assert.Equal(PageState.Loading, scene.Shell.Disk.State);
        return scene;
    }

    private static void ReadProtected(Scene scene)
    {
        scene.Shell.Disk.ReadProtectedCommand.Execute(null);
        Scene.Settle();
        Answer(scene, isAccepted: true);
    }

    private static void Answer(Scene scene, bool isAccepted)
    {
        (isAccepted ? scene.Shell.Dialog!.ConfirmCommand : scene.Shell.Dialog!.CancelCommand).Execute(null);
        Scene.Settle();
    }
}
