using Avalonia.Headless.XUnit;
using ShintView.Core.Alerts;
using ShintView.Core.Measures;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Screens;

public sealed class PastPageTests
{

    [AvaloniaFact]
    public void EveryDayIsWrittenOnceWithItsChanges()
    {
        using var scene = Open();
        var rows = scene.Shell.Past!.Changes;
        Assert.Equal(["Today", "Yesterday"], rows.Select(row => row.Day).OfType<string>().Take(2));
        Assert.Equal(rows.Count(row => row.StartsDay), rows.Select(row => row.Day).OfType<string>().Distinct().Count());
        Assert.Contains(rows, row => row is { Name: "Firefox", What: "Application updated, from 135.0 to 136.0" });
        Assert.Contains(rows, row => row is { Name: "OBS Studio", What: "Now starts with Windows" });
        Assert.Contains(rows, row => row is { Name: "Realtek Audio", What: "Driver updated, from 6.0.9700.1 to 6.0.9812.1" });
        Assert.Contains(rows, row => row is { Name: "Blender", What: "Application installed or updated, version 4.3.2", When: "" });
    }

    [AvaloniaFact]
    public void OpeningThePageLooksAtThePcAgain()
    {
        using var scene = Open();
        scene.Inventory.Now = scene.Inventory.Now with { Applications = [.. scene.Inventory.Now.Applications!, new("VLC", "3.0.21")] };
        scene.GoTo(scene.Shell.Home);
        Assert.Contains(scene.OpenPast().Changes, row => row is { Name: "VLC", What: "Application installed, version 3.0.21" });
    }

    [AvaloniaFact]
    public void TwoLooksAtTheSameTimeAreOnlyOne()
    {
        using var scene = Open();
        scene.Inventory.Pending = new TaskCompletionSource();
        var first = scene.Shell.Past!.LookAsync();
        Assert.Same(first, scene.Shell.Past.LookAsync());
        scene.Inventory.Pending.SetResult();
        Scene.WaitFor(first);
        Assert.True(first.IsCompletedSuccessfully);
    }

    [AvaloniaFact]
    public void NothingIsErasedWithoutTheUserAgreeing()
    {
        using var scene = Open();
        var past = scene.Shell.Past!;
        past.EraseCommand.Execute(null);
        Scene.Settle();
        scene.Shell.Dialog!.CancelCommand.Execute(null);
        Scene.Settle();
        Assert.True(past.HasChanges);

        var erasing = past.EraseCommand.ExecuteAsync(null);
        Scene.Settle();
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.WaitFor(erasing);
        Assert.False(past.HasChanges);
        Assert.True(past.IsEmpty);
        Assert.Empty(scene.ChangeFile.Load()!.Changes);
        Assert.Empty(scene.SlowdownFile.Load()!);
        Assert.False(past.HasAnything);
        scene.GoTo(scene.Shell.Home);
        Assert.True(scene.OpenPast().IsEmpty);
    }

    [AvaloniaFact]
    public void ASlowdownTellsWhoAndWhatChangedJustBefore()
    {
        using var scene = Open();
        var rows = scene.Shell.Past!.Slowdowns;
        Assert.Equal(3, rows.Count);
        Assert.Equal(("Today", "HandBrake used more than half of the processor"), (rows[0].Day, rows[0].Title));
        Assert.Equal(("Yesterday", "Google Chrome used almost all of the memory"), (rows[1].Day, rows[1].Title));
        Assert.Equal("The processor was almost at its limit", rows[2].Title);
        Assert.StartsWith("For 12 minutes. Using the most at that moment: Google Chrome", rows[1].Details, StringComparison.Ordinal);
        Assert.EndsWith("This may not be the cause.", rows[0].Before, StringComparison.Ordinal);
        Assert.Contains("OBS Studio", rows[0].Before, StringComparison.Ordinal);
        Assert.False(rows[2].HasBefore);
    }

    [AvaloniaFact]
    public void ANewSlowdownNeverReplacesTheOldOnes()
    {
        using var scene = new Scene(clock: new SampleClock(SamplePast.Now));
        scene.SlowdownFile.Save(SamplePast.Slowdowns);
        var past = scene.Shell.Past!;
        var busy = new Diagnosis(AlertLevel.High, Measure.Processor, "processor.high.many");
        Assert.True(past.Recorder.Add(SamplePast.Now, new Verdict(busy, [busy]), [], 1));
        Scene.WaitFor(past.KeepSlowdownsAsync());
        Assert.Equal(4, scene.SlowdownFile.Load()!.Count);
    }

    [AvaloniaFact]
    public void TheHomePageOpensTheSlowdowns()
    {
        using var scene = Open();
        scene.GoTo(scene.Shell.Home);
        scene.Shell.Home.Extras!.OpenPast!.Execute(null);
        Assert.Same(scene.Shell.Past, scene.Shell.Current.Page);
        Assert.True(scene.Shell.Past!.ShowsSlowdowns);
    }

    private static Scene Open()
    {
        var scene = new Scene(clock: new SampleClock(SamplePast.Now));
        scene.ChangeFile.Save(SamplePast.Memory);
        scene.SlowdownFile.Save(SamplePast.Slowdowns);
        scene.Inventory.Now = SamplePast.Memory.Seen;
        scene.OpenPast();
        return scene;
    }
}
