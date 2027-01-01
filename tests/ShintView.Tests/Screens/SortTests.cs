using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using ShintView.App.ViewModels;
using ShintView.Core.Disk;
using ShintView.Core.Services;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Screens;

public sealed class SortTests(ITestOutputHelper output)
{
    public static void WaitForSearch(Scene scene)
    {
        Scene.Settle();
        Assert.True(SpinWait.SpinUntil(
            () =>
            {
                Scene.Settle();
                return !scene.Shell.Disk.IsSearching;
            },
            TimeSpan.FromSeconds(30)));
        Scene.Settle();
    }

    [AvaloniaFact]
    public void PressingAColumnTitleSortsTheTreeAndPressingAgainTurnsItAround()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        var disk = scene.Shell.Disk;
        var first = disk.Rows![0].Name;
        Assert.Equal("Program Files (x86)", first);

        Press(scene, "Name");
        Assert.Equal(["hiberfil.sys", "pagefile.sys", "Program Files", "Program Files (x86)", "swapfile.sys", "Users", "Windows"], disk.Rows!.Select(row => row.Name));
        Assert.Equal("From A to Z", disk.NameHeader.Order);
        Press(scene, "Name");
        Assert.Equal("Windows", disk.Rows![0].Name);
        Press(scene, "Size");
        Assert.Equal(first, disk.Rows![0].Name);
        Press(scene, "Size");
        Assert.Equal("swapfile.sys", disk.Rows![0].Name);
        Press(scene, "Modified");
        Assert.Equal("Newest first", disk.DateHeader.Order);
        Assert.Contains("sys", disk.Rows![0].Name, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void AnOpenFolderIsSortedTooAndTheSelectionStays()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        var disk = scene.Shell.Disk;
        var video = SampleDisk.Find(disk.Tree!, "Users", "Camille", "Videos", "Mariage Léa et Tom.mov");
        disk.Selected = video;
        Press(scene, "Name");
        Assert.Equal(video, disk.SelectedRow!.Node);
        var names = disk.Rows!.Select(row => row.Name).ToList();
        Assert.True(names.IndexOf("AppData") < names.IndexOf("Documents"));
        Assert.True(names.IndexOf("Captures") < names.IndexOf("Vacances Bretagne 2024.mp4"));
    }

    [AvaloniaFact]
    public void AListIsSortedFromItsTitlesWithTheKeyboardToo()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        var disk = scene.Shell.Disk;
        disk.FilterIndex = (int)DiskFilter.Largest;
        Scene.Settle();
        var title = Title(scene, "Name");
        title.Focus(NavigationMethod.Tab);
        scene.Window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        scene.Window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Scene.Settle();
        Assert.Equal(20, disk.Found.Count);
        Assert.Equal(disk.Found.Select(row => row.Item), new DiskOrder(DiskSort.Name, false).Of([.. disk.Found.Select(row => row.Item)]));
        Assert.True(Title(scene, "Name").IsFocused);
        Assert.Single(scene.Disk.Searches);
    }

    [AvaloniaFact]
    public void TypingANameShowsWhatHasItAndClearingShowsTheMapAgain()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        var disk = scene.Shell.Disk;
        disk.FilterIndex = (int)DiskFilter.Largest;
        Scene.Settle();
        var box = scene.Window.GetVisualDescendants().OfType<TextBox>().Single(box => box is { Name: "SearchBox", IsEffectivelyVisible: true });
        box.Focus();
        scene.Window.KeyTextInput("mariage lea");
        WaitForSearch(scene);
        Assert.True(disk.ShowsList);
        Assert.Equal(0, disk.FilterIndex);
        Assert.Equal(["Mariage Léa et Tom.mov", "Mariage Léa et Tom (1).mov"], disk.Found.Select(row => row.Name));
        Assert.StartsWith("Items found: 2.", disk.FoundNote, StringComparison.Ordinal);
        Assert.Single(scene.Disk.Scans);
        Assert.Equal([DiskFilter.Largest], scene.Disk.Searches);

        scene.Window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Scene.Settle();
        Assert.Equal("", disk.Search);
        Assert.True(disk.ShowsMap);
    }

    [AvaloniaFact]
    public void AResultIsShownOnTheMap()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        var disk = scene.Shell.Disk;
        disk.Search = "*.iso";
        WaitForSearch(scene);
        scene.Window.GetVisualDescendants().OfType<TextBlock>().First(text => text.Text == "ubuntu-24.04-desktop-amd64.iso")
            .FindAncestorOfType<ListBox>()!.SelectedIndex = 0;
        scene.Window.GetVisualDescendants().OfType<ListBox>().Single(list => list is { Name: "List", IsEffectivelyVisible: true })
            .ContainerFromIndex(0)!.Focus();
        scene.Window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Scene.Settle();
        Assert.True(disk.ShowsMap);
        Assert.Equal("Downloads", disk.Tree!.Name(disk.Folder));
        Assert.Equal("ubuntu-24.04-desktop-amd64.iso", disk.Selection!.Name);
        Assert.Equal("ubuntu-24.04-desktop-amd64.iso", disk.SelectedRow!.Name);

        disk.OpenCommand.Execute(DiskTree.Root);
        disk.Selected = SampleDisk.Find(disk.Tree, "Users");
        Scene.Settle();
        scene.Window.GetVisualDescendants().OfType<ListBox>().Single(list => list is { Name: "Tree", IsEffectivelyVisible: true })
            .ContainerFromIndex(disk.Rows!.ToList().FindIndex(row => row.Name == "Users"))!.Focus();
        scene.Window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Scene.Settle();
        Assert.Equal("Users", disk.Tree.Name(disk.Folder));
    }

    [AvaloniaTheory]
    [InlineData("a")]
    [InlineData("??")]
    public void ATooShortNameSaysWhatToDo(string typed)
    {
        using var scene = new Scene();
        scene.ScanDisk();
        scene.Shell.Disk.Search = typed;
        WaitForSearch(scene);
        Assert.Equal("Type at least 2 letters of the name.", scene.Shell.Disk.FoundNote);
        Assert.Empty(scene.Shell.Disk.Found);
    }

    [AvaloniaFact]
    public void ARecycledResultLeavesTheSearch()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        var disk = scene.Shell.Disk;
        disk.Search = "mariage";
        WaitForSearch(scene);
        disk.RecycleFoundCommand.Execute(disk.Found[0]);
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        WaitForSearch(scene);
        Assert.Equal(["Mariage Léa et Tom (1).mov"], disk.Found.Select(row => row.Name));
        Assert.StartsWith("Items found: 1.", disk.FoundNote, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void TheWindowStaysFreeWithAMillionFiles()
    {
        using var scene = new Scene(disk: new SampleDiskActions { PendingScan = new() });
        scene.Disk.PendingScan!.SetResult(SampleMillion.Tree);
        scene.ScanDisk();
        var disk = scene.Shell.Disk;

        Measure("typing", () => disk.Search = "photo");
        WaitForSearch(scene);
        Assert.Equal(FileSearch.MostFiles, disk.Found.Count);
        Assert.Matches(@"^Items found: \d{2,3},\d{3}\. Only the first 200 are shown", disk.FoundNote);
        Measure("clearing", () => disk.Search = "");

        Measure("opening a folder of 100,000 files", () => disk.OpenCommand.Execute(SampleDisk.Find(disk.Tree!, "Users", "Huge")));
        var before = disk.Rows;
        Measure("sorting it by name", () => disk.SortByCommand.Execute(DiskSort.Name));
        var clock = Stopwatch.StartNew();
        Assert.True(SpinWait.SpinUntil(
            () =>
            {
                Scene.Settle();
                return disk.Rows != before;
            },
            TimeSpan.FromSeconds(30)));
        output.WriteLine($"the sorted lines arrive after {clock.ElapsedMilliseconds} ms");
        Assert.Equal(100_000, disk.Rows!.Count);
        Assert.StartsWith("cache ", disk.Rows[0].Name, StringComparison.Ordinal);

        void Measure(string what, Action action)
        {
            var clock = Stopwatch.StartNew();
            action();
            output.WriteLine($"{what}: the window waited {clock.ElapsedMilliseconds} ms");
            Assert.InRange(clock.Elapsed, TimeSpan.Zero, TimeSpan.FromMilliseconds(500));
        }
    }

    private static Button Title(Scene scene, string text) => scene.Window.GetVisualDescendants().OfType<Button>()
        .Single(button => button is { IsEffectivelyVisible: true, DataContext: SortHeader header } && header.Text == text);

    private static void Press(Scene scene, string text)
    {
        var button = Title(scene, text);
        var place = button.TranslatePoint(new(button.Bounds.Width / 2, button.Bounds.Height / 2), scene.Window)!.Value;
        scene.Window.MouseDown(place, MouseButton.Left);
        scene.Window.MouseUp(place, MouseButton.Left);
        Scene.Settle();
    }
}
