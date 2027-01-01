using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using ShintView.App.ViewModels;
using ShintView.Core.Disk;
using ShintView.Core.Services;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Screens;

public sealed class ListTopTests
{
    [AvaloniaFact]
    public void ADiskListStartsAtTheTopAfterAnotherTabOrAClearedSearch()
    {
        using var scene = new Scene();
        scene.Disk.MoreApplications.AddRange(Enumerable.Range(1, 60).Select(number =>
            new FoundItem($"Game {number}", @"D:\Games", number << 20, SamplePc.Now, FileCategory.Games) { ApplicationId = $"{number}" }));
        scene.ScanDisk();
        var disk = scene.Shell.Disk;
        disk.FilterIndex = (int)DiskFilter.Largest;
        Scene.Settle();
        ScrollToTheEnd(scene, "List");
        disk.FilterIndex = (int)DiskFilter.Applications;
        Scene.Settle();
        Assert.Equal(0, Scroller(scene, "List").Offset.Y);
        Assert.Contains(scene.Window.GetVisualDescendants().OfType<TextBlock>(), text => text is { IsEffectivelyVisible: true, Text: "Baldur's Gate 3" });

        ScrollToTheEnd(scene, "List");
        disk.Search = "mp4";
        SortTests.WaitForSearch(scene);
        Assert.Equal(0, Scroller(scene, "List").Offset.Y);
        ScrollToTheEnd(scene, "List");
        disk.Search = "a";
        disk.Search = "jpg";
        SortTests.WaitForSearch(scene);
        Assert.Equal(0, Scroller(scene, "List").Offset.Y);
    }

    [AvaloniaFact]
    public void TheTreeStartsAtTheTopOnceTheSearchIsClearedExceptForAChosenResult()
    {
        using var scene = new Scene(height: 640);
        scene.ScanDisk();
        var disk = scene.Shell.Disk;
        disk.OpenCommand.Execute(SampleDisk.Find(disk.Tree!, "Users", "Camille"));
        foreach (var folder in disk.Rows!.Where(row => row.IsFolder).ToArray())
        {
            disk.ToggleCommand.Execute(folder);
        }

        Scene.Settle();
        ScrollToTheEnd(scene, "Tree");
        disk.Search = "mp4";
        SortTests.WaitForSearch(scene);
        disk.Search = "";
        Scene.Settle();
        Assert.Equal(0, Scroller(scene, "Tree").Offset.Y);

        disk.Search = "Vacances Bretagne 2024";
        SortTests.WaitForSearch(scene);
        disk.ShowOnMapCommand.Execute(disk.Found[0]);
        Scene.Settle();
        var chosen = scene.Window.GetVisualDescendants().OfType<ListBoxItem>().Single(row => row.DataContext is DiskRow { Name: "Vacances Bretagne 2024.mp4" });
        Assert.InRange(chosen.TranslatePoint(default, Scroller(scene, "Tree"))!.Value.Y, 0, Scroller(scene, "Tree").Viewport.Height);
    }

    [AvaloniaFact]
    public void AProgramListStartsAtTheTopAfterAnotherTabOrAClearedSearch()
    {
        using var scene = new Scene(height: 640);
        scene.GoTo(scene.Shell.Programs);
        var programs = scene.Shell.Programs;
        programs.Show([.. Enumerable.Range(0, 4).SelectMany(copy => scene.State.Programs.Select(program => program with { Id = $"{program.Id} {copy}" }))]);
        Scene.Settle();
        ScrollToTheEnd(scene, "List");
        programs.TabIndex = 1;
        Scene.Settle();
        programs.TabIndex = 0;
        Scene.Settle();
        Assert.Equal(0, Scroller(scene, "List").Offset.Y);

        programs.Search = "e";
        Scene.Settle();
        ScrollToTheEnd(scene, "List");
        programs.Search = "";
        Scene.Settle();
        Assert.Equal(0, Scroller(scene, "List").Offset.Y);
    }

    private static ScrollViewer Scroller(Scene scene, string list) => scene.Window.GetVisualDescendants().OfType<ListBox>()
        .Single(box => box.Name == list && box.IsEffectivelyVisible).GetVisualDescendants().OfType<ScrollViewer>().First();

    private static void ScrollToTheEnd(Scene scene, string list)
    {
        var scroller = Scroller(scene, list);
        scroller.Offset = new Vector(0, scroller.Extent.Height);
        Scene.Settle();
        Assert.True(scroller.Offset.Y > 0, $"{scroller.Extent} in {scroller.Viewport}");
    }
}
