using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using ShintView.App.Controls;
using ShintView.App.Theme;
using ShintView.App.ViewModels;
using ShintView.App.Views;
using ShintView.Core.Alerts;
using ShintView.Core.Disk;
using ShintView.Core.Measures;
using ShintView.Core.Services;
using ShintView.Core.Widgets;
using ShintView.Tests.Samples;
using SkiaSharp;

namespace ShintView.Tests.Screens;

public sealed class InteractionTests
{
    [AvaloniaFact]
    public void TheMenuOpensEveryPage()
    {
        using var scene = new Scene();
        foreach (var item in scene.Shell.Navigation)
        {
            Click(scene, Find<ListBoxItem>(scene, row => Equals(row.DataContext, item)));
            Assert.Same(item, scene.Shell.Current);
        }
    }

    [AvaloniaFact]
    public void TheLanguageChangesFromHomeWithoutRestarting()
    {
        using var scene = new Scene();
        Assert.Contains("Settings", TextsOf(scene));
        Click(scene, Find<ListBoxItem>(scene, item => item.Content as string == "Français" || TextIn(item, "Français")));
        var texts = TextsOf(scene);
        Assert.Contains("Réglages", texts);
        Assert.Contains("Voir les programmes", texts);
        Assert.DoesNotContain("Settings", texts);
    }

    [AvaloniaFact]
    public void TheMainButtonLeadsToTheCause()
    {
        using var disk = new Scene(state: SamplePc.Watch);
        Click(disk, Find<Button>(disk, button => button.Classes.Contains("primary")));
        Assert.Same(disk.Shell.Disk, disk.Shell.Current.Page);

        using var memory = new Scene(state: SamplePc.High);
        Click(memory, Find<Button>(memory, button => button.Classes.Contains("primary")));
        Assert.Same(memory.Shell.Programs, memory.Shell.Current.Page);
    }

    [AvaloniaFact]
    public void TheFirstLaunchKeepsTheChoices()
    {
        using var chosen = new Scene(isFirstLaunch: true);
        var welcome = chosen.Shell.Welcome!;
        Assert.False(welcome.StartsWithWindows);
        welcome.NextCommand.Execute(null);
        welcome.SelectedModel = welcome.Models[2];
        welcome.NextCommand.Execute(null);
        welcome.NextCommand.Execute(null);
        Assert.Null(chosen.Shell.Welcome);
        Assert.Equal(WidgetModel.Complete, chosen.Shell.Preferences.Widget.Model);
        Assert.True(chosen.Shell.Preferences.LooksForUpdates);

        using var skipped = new Scene(isFirstLaunch: true);
        var before = skipped.Shell.Preferences.Widget;
        Click(skipped, Skip());
        Click(skipped, Skip());
        Assert.Equal(before, skipped.Shell.Preferences.Widget);
        Assert.False(skipped.Shell.Preferences.StartsWithWindows);
        Assert.False(skipped.Shell.Preferences.LooksForUpdates);
        Assert.False(Skip().IsEffectivelyVisible);

        Button Skip() => skipped.Window.GetVisualDescendants().OfType<Button>().Single(button => button.Content is "Skip");
    }

    [AvaloniaFact]
    public void SkippingAStepKeepsWhatWasJustChosen()
    {
        using var scene = new Scene(isFirstLaunch: true);
        var welcome = scene.Shell.Welcome!;
        welcome.NextCommand.Execute(null);
        Scene.Settle();
        welcome.SelectedModel = welcome.Models[2];
        welcome.StartsWithWindows = true;
        Click(scene, scene.Window.GetVisualDescendants().OfType<Button>().Single(button => button.Content is "Skip"));
        Assert.True(welcome.IsUpdateStep);
        Assert.Equal(WidgetModel.Complete, scene.Shell.Preferences.Widget.Model);
        Assert.True(scene.Shell.Preferences.StartsWithWindows);
    }

    [AvaloniaFact]
    public void AProgramIsClosedNicelyFirst()
    {
        using var scene = new Scene();
        scene.GoTo(scene.Shell.Programs);
        Click(scene, CloseButton(scene, "discord"));
        Assert.Equal(["discord"], scene.Programs.Asked);
        Assert.Empty(scene.Programs.Forced);
        Assert.Null(scene.Shell.Dialog);
    }

    [AvaloniaFact]
    public void ForcingNeedsAnAnswerAndEscapeMeansNo()
    {
        using var scene = new Scene();
        scene.Programs.ClosesNicely = false;
        scene.GoTo(scene.Shell.Programs);

        Click(scene, CloseButton(scene, "discord"));
        Assert.NotNull(scene.Shell.Dialog);
        Press(scene, PhysicalKey.Escape);
        Assert.Null(scene.Shell.Dialog);
        Assert.Empty(scene.Programs.Forced);

        Click(scene, CloseButton(scene, "discord"));
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
        Assert.Equal(["discord"], scene.Programs.Forced);
    }

    [AvaloniaFact]
    public void VitalProgramsHaveNoCloseButton()
    {
        using var scene = new Scene();
        var locked = scene.Shell.Programs.Rows.Where(row => row.IsLocked).ToArray();
        Assert.Equal(["defender", "dwm", "explorer", "shintview"], locked.Select(row => row.Id).Order());
        Assert.All(locked, row => Assert.False(row.CanClose));
        Assert.All(locked, row => Assert.NotEmpty(row.LockReason));
    }

    [AvaloniaFact]
    public void ProgramsAreSortedAndSearched()
    {
        using var scene = new Scene();
        var programs = scene.Shell.Programs;
        Assert.Equal("chrome", programs.Rows[0].Id);
        programs.SortByCommand.Execute(ProgramSort.Disk);
        Assert.Equal("steam", programs.Rows[0].Id);
        programs.SortByCommand.Execute(ProgramSort.Name);
        Assert.Equal("Antimalware Service Executable", programs.Rows[0].Name);
        programs.SortByCommand.Execute(ProgramSort.Name);
        Assert.Equal("Windows Explorer", programs.Rows[0].Name);
        programs.Search = "SPOT";
        Assert.Equal("spotify", Assert.Single(programs.Rows).Id);
    }

    [AvaloniaFact]
    public void TheMapAndTheListShareTheirSelection()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        var disk = scene.Shell.Disk;
        var map = Find<DiskMap>(scene, _ => true);
        var videos = SampleDisk.Find(SampleDisk.Tree, "Users", "Camille", "Videos");

        ClickAt(scene, map, map.Tiles.Single(tile => tile.Node == videos).Bounds);
        Assert.Equal(videos, disk.Selected);
        Assert.Equal(videos, disk.SelectedRow?.Node);

        var windows = disk.Rows!.Single(row => row.Name == "Windows");
        Click(scene, Find<ListBoxItem>(scene, item => Equals(item.DataContext, windows)));
        Assert.Equal(windows.Node, map.Selected);
    }

    [AvaloniaFact]
    public void ADoubleClickEntersAFolderAndTheTrailComesBack()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        var disk = scene.Shell.Disk;
        var map = Find<DiskMap>(scene, _ => true);
        var videos = SampleDisk.Find(SampleDisk.Tree, "Users", "Camille", "Videos");
        var tile = map.Tiles.Single(item => item.Node == videos).Bounds;
        ClickAt(scene, map, tile);
        ClickAt(scene, map, tile);
        Assert.Equal(videos, disk.Folder);
        Assert.Equal([@"C:\", "Users", "Camille", "Videos"], disk.Crumbs.Select(crumb => crumb.Name));

        Press(scene, PhysicalKey.Backspace);
        Assert.Equal(SampleDisk.Tree.Parent(videos), disk.Folder);
        Click(scene, Find<Button>(scene, button => button.DataContext is Crumb { Node: DiskTree.Root }));
        Assert.Equal(DiskTree.Root, disk.Folder);
    }

    [AvaloniaFact]
    public void APathInOneFrameIsEnteredAtItsEnd()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        var disk = scene.Shell.Disk;
        var map = Find<DiskMap>(scene, _ => true);
        var frame = map.Tiles.Single(tile => tile.Kind == TileKind.OpenFolder && disk.Tree!.Name(tile.Node) == "Program Files (x86)");
        var header = frame.Bounds with { Height = 20 };
        ClickAt(scene, map, header);
        Assert.Equal("Program Files (x86)", disk.Selection!.Name);
        ClickAt(scene, map, header);
        Assert.Equal("common", disk.Tree!.Name(disk.Folder));
    }

    [AvaloniaFact]
    public void TheArrowsGoWhereTheyPoint()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        var disk = scene.Shell.Disk;
        var map = Find<DiskMap>(scene, _ => true);
        map.Focus();
        Press(scene, PhysicalKey.ArrowRight);
        Assert.Equal("Baldurs Gate 3", disk.Selection!.Name);
        Press(scene, PhysicalKey.ArrowDown);
        Assert.Equal("Hogwarts Legacy", disk.Selection!.Name);
        Press(scene, PhysicalKey.ArrowUp);
        Press(scene, PhysicalKey.ArrowRight);
        Assert.Equal("Videos", disk.Selection!.Name);
        Press(scene, PhysicalKey.Enter);
        Assert.Equal("Videos", disk.Tree!.Name(disk.Folder));
    }

    [AvaloniaFact]
    public void SmallItemsAreCountedAndLeadToTheList()
    {
        var builder = new DiskTreeBuilder(@"C:\");
        builder.AddFile(DiskTree.Root, "big.iso", 5L << 30, SamplePc.Now, FileCategory.Archives);
        for (var index = 0; index < 1500; index++)
        {
            builder.AddFile(DiskTree.Root, $"small {index}", (1500 - index) << 10, SamplePc.Now, FileCategory.Other);
        }

        using var scene = new Scene(disk: new SampleDiskActions { PendingScan = new() });
        scene.Disk.PendingScan!.SetResult(builder.Build());
        scene.ScanDisk();
        var map = Find<DiskMap>(scene, _ => true);
        var small = map.Tiles.Single(tile => tile.Kind == TileKind.SmallItems);
        Assert.Equal("Small items: 1,500 (1.1\u00A0GB)", map.SmallItemsText!(small)[0]);
        ClickAt(scene, map, small.Bounds);
        Assert.Equal("small 0", scene.Shell.Disk.SelectedRow!.Name);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void OpeningAFolderGlidesOnlyWhenWindowsWantsAnimations(bool wantsAnimations)
    {
        using var scene = new Scene();
        scene.Window.Classes.Set("motion", wantsAnimations);
        scene.ScanDisk();
        var map = Find<DiskMap>(scene, _ => true);
        var before = map.Openings;
        scene.Shell.Disk.OpenCommand.Execute(SampleDisk.Find(scene.Shell.Disk.Tree!, "Users"));
        Assert.Equal(!wantsAnimations, map.Openings == before + 1);
    }

    [AvaloniaFact]
    public void TheSheetSaysIfAnItemCanBeDeletedAndNeverPromisesIt()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        var disk = scene.Shell.Disk;
        disk.Selected = SampleDisk.Find(disk.Tree!, "Windows");
        Assert.Equal(("Do not delete.", "Windows or a program needs it."), (disk.Selection!.Advice, disk.Selection.AdviceReason));
        disk.Selected = SampleDisk.Find(disk.Tree!, "Users", "Camille", "Downloads", "Sauvegarde telephone.zip");
        Assert.Equal(("Check it yourself.", "ShintView does not know if you need it."), (disk.Selection!.Advice, disk.Selection.AdviceReason));
        var texts = Directory.EnumerateFiles(Path.Combine(Repository.Root, "src/ShintView.Core/Languages"), "*.json").SelectMany(File.ReadLines).Where(line => line.Contains("\"delete.", StringComparison.Ordinal)).ToArray();
        Assert.Equal(14, texts.Length);
        Assert.All(texts, text => Assert.DoesNotMatch("(?i)sans danger|inutile|safe|useless", text));
    }

    [AvaloniaFact]
    public void NothingGoesToTheRecycleBinWithoutAYes()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        var disk = scene.Shell.Disk;
        disk.Selected = SampleDisk.Find(SampleDisk.Tree, "Users", "Camille", "Videos", "Vacances Bretagne 2024.mp4");
        disk.RecycleCommand.Execute(null);
        Assert.Equal(["Vacances Bretagne 2024.mp4", "18.4\u00A0GB", @"C:\Users\Camille\Videos"], scene.Shell.Dialog!.Facts.Select(fact => fact.Value));
        Scene.Settle();
        Press(scene, PhysicalKey.Escape);
        Assert.Empty(scene.Disk.Recycled);

        disk.RecycleCommand.Execute(null);
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
        Assert.Equal([@"C:\Users\Camille\Videos\Vacances Bretagne 2024.mp4"], scene.Disk.Recycled);
        Assert.Null(disk.Selected);
        Assert.Null(disk.Tree!.Find(@"C:\Users\Camille\Videos\Vacances Bretagne 2024.mp4"));
        Assert.DoesNotContain(Find<DiskMap>(scene, _ => true).Tiles, tile => disk.Tree.Name(tile.Node) == "Vacances Bretagne 2024.mp4");
    }

    [AvaloniaFact]
    public void ARefusalOfTheRecycleBinIsExplainedAndNothingMoves()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        var disk = scene.Shell.Disk;
        disk.Selected = SampleDisk.Find(SampleDisk.Tree, "Users", "Camille", "Videos", "Vacances Bretagne 2024.mp4");
        scene.Disk.RecycleResult = RecycleResult.TooBigForTheBin;
        disk.RecycleCommand.Execute(null);
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
        Assert.StartsWith("The Recycle Bin cannot keep this item. It is probably too big.", scene.Shell.Dialog!.Text, StringComparison.Ordinal);
        Press(scene, PhysicalKey.Escape);
        Assert.Null(scene.Shell.Dialog);
        Assert.NotNull(disk.Tree!.Find(@"C:\Users\Camille\Videos\Vacances Bretagne 2024.mp4"));
    }

    [AvaloniaFact]
    public void TheLastCopyOfAFileIsNeverOfferedForDeletion()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        var disk = scene.Shell.Disk;
        disk.FilterIndex = (int)DiskFilter.Duplicates;
        Scene.Settle();
        Assert.Equal(4, disk.Found.Count);
        disk.RecycleFoundCommand.Execute(disk.Found[1]);
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
        Assert.Equal([@"C:\Users\Camille\Videos\Mariage Léa et Tom.mov"], Assert.Single(scene.Disk.OtherCopies));
        Assert.Equal(["IMG_001.jpg", "IMG_001 (1).jpg"], disk.Found.Select(row => row.Name));
    }

    [AvaloniaFact]
    public void ChangingTheLanguageKeepsTheListWithoutSearchingAgain()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        var disk = scene.Shell.Disk;
        disk.FilterIndex = (int)DiskFilter.Duplicates;
        Scene.Settle();
        ShintView.App.Theme.Texts.Current.Use("fr");
        Scene.Settle();
        Assert.Equal([DiskFilter.Duplicates], scene.Disk.Searches);
        Assert.StartsWith("Copie 1 sur 2", disk.Found[0].Location, StringComparison.Ordinal);
        Assert.Equal((int)DiskFilter.Duplicates, disk.FilterIndex);
    }

    [AvaloniaFact]
    public void AProgramIsUninstalledByItsOwnUninstallerAfterAYes()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        var disk = scene.Shell.Disk;
        disk.FilterIndex = (int)DiskFilter.Applications;
        Scene.Settle();
        Assert.All(disk.Found, row => Assert.True(row is { CanUninstall: true, CanRecycle: false }));
        Assert.Equal([null, null, null, "estimate", "Unknown size"], disk.Found.Select(row => row.SizeNote));
        Assert.EndsWith("\u00A0GB estimate", disk.Found[3].ToString(), StringComparison.Ordinal);
        Assert.Equal("Blender 4.5, Unknown size", disk.Found[4].ToString());
        disk.UninstallCommand.Execute(disk.Found[0]);
        scene.Shell.Dialog!.CancelCommand.Execute(null);
        Assert.Empty(scene.Disk.Uninstalled);
        scene.Disk.UninstallResult = UninstallResult.Failed;
        disk.UninstallCommand.Execute(disk.Found[0]);
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
        Assert.Equal(["Baldur's Gate 3"], scene.Disk.Uninstalled);
        Assert.Equal("The uninstaller did not open", scene.Shell.Dialog!.Title);
    }

    [AvaloniaFact]
    public void ACancelledUninstallShowsNoErrorAndASecondLaunchIsExplained()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        var disk = scene.Shell.Disk;
        disk.FilterIndex = (int)DiskFilter.Applications;
        Scene.Settle();
        foreach (var result in new[] { UninstallResult.Opened, UninstallResult.Cancelled })
        {
            scene.Disk.UninstallResult = result;
            disk.UninstallCommand.Execute(disk.Found[0]);
            scene.Shell.Dialog!.ConfirmCommand.Execute(null);
            Scene.Settle();
            Assert.Null(scene.Shell.Dialog);
        }

        scene.Disk.UninstallResult = UninstallResult.AlreadyOpen;
        disk.UninstallCommand.Execute(disk.Found[0]);
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
        Assert.Equal("The uninstaller is already open", scene.Shell.Dialog?.Title);
    }

    [AvaloniaFact]
    public void AnUninstalledProgramLeavesTheListWhenShintViewComesBack()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        var disk = scene.Shell.Disk;
        disk.FilterIndex = (int)DiskFilter.Applications;
        Scene.Settle();
        var rows = disk.Found;
        scene.Window.Activate();
        Scene.Settle();
        Assert.Same(rows, disk.Found);
        scene.Disk.NoLongerInstalled.Add("Baldur's Gate 3");
        scene.Window.Activate();
        Scene.Settle();
        Assert.Equal(["Hogwarts Legacy", "Adobe Photoshop 2025", "Microsoft Office", "Blender 4.5"], disk.Found.Select(row => row.Name));
        Assert.Equal([DiskFilter.Applications], scene.Disk.Searches);
    }

    [AvaloniaFact]
    public async Task AProgramRemovedAfterItsUninstallerIsGoneLeavesTheListToo()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        var disk = scene.Shell.Disk;
        disk.FilterIndex = (int)DiskFilter.Applications;
        Scene.Settle();
        disk.UninstallCommand.Execute(disk.Found[0]);
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
        scene.Disk.NoLongerInstalled.Add("Baldur's Gate 3");
        for (var wait = 0; wait < 100 && disk.Found.Count == 5; wait++)
        {
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        Assert.Equal("Hogwarts Legacy", disk.Found[0].Name);
        Assert.True(disk.UninstallCommand.CanExecute(disk.Found[0]));
    }

    [AvaloniaFact]
    public void AnotherDiskWithTheSameLetterAndSizeHasNoResultYet()
    {
        using var scene = new Scene(disk: TwoDisks());
        var disk = scene.Shell.Disk;
        disk.SelectedDrive = disk.Drives[1];
        scene.ScanDisk();
        scene.Disk.Drives = [SampleDisk.Main, disk.Drives[1].Drive with { Serial = 7 }];
        scene.GoTo(scene.Shell.Home);
        scene.GoTo(disk);
        Assert.Equal(@"D:\", disk.SelectedDrive?.Drive.Root);
        Assert.True(disk is { IsEmpty: true, Tree: null });
    }

    [AvaloniaFact]
    public void ChangingTabStopsTheSearchThatWasRunning()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        var disk = scene.Shell.Disk;
        scene.Disk.PendingSearch = new TaskCompletionSource();
        disk.FilterIndex = (int)DiskFilter.Duplicates;
        Assert.True(disk is { IsSearching: true, HasFound: false, FindsNothing: false });
        scene.Disk.PendingSearch = null;
        disk.FilterIndex = (int)DiskFilter.Largest;
        Scene.Settle();
        Assert.False(disk.IsSearching);
        Assert.Equal(20, disk.Found.Count);
    }

    [AvaloniaFact]
    public void EveryLineOfAListHasASpokenName()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        var disk = scene.Shell.Disk;
        Check();
        disk.FilterIndex = (int)DiskFilter.Largest;
        Check();
        scene.GoTo(scene.Shell.Programs);
        Check();
        scene.Shell.Programs.TabIndex = 2;
        Check();
        scene.GoTo(scene.Shell.Widget);
        Check();

        void Check()
        {
            Scene.Settle();
            var lines = scene.Window.GetVisualDescendants().OfType<ListBoxItem>().Where(line => line.IsEffectivelyVisible).ToArray();
            Assert.NotEmpty(lines);
            Assert.All(lines, line => Assert.Matches("^[^{]+$", ControlAutomationPeer.CreatePeerForElement(line).GetName()));
        }
    }

    [AvaloniaFact]
    public void MessagesCanBeReadByAScreenReader()
    {
        using var scene = new Scene();
        scene.Shell.Settings.WasRepaired = true;
        scene.GoTo(scene.Shell.Settings);
        var message = Find<TextBlock>(scene, text => text.Text?.StartsWith("Your settings file was damaged", StringComparison.Ordinal) == true);
        Assert.True(ControlAutomationPeer.CreatePeerForElement(message).IsControlElement());
    }

    [AvaloniaFact]
    public void LockedFilesAreNeverOfferedForDeletion()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        var disk = scene.Shell.Disk;
        disk.FilterIndex = (int)DiskFilter.Largest;
        Assert.Equal(20, disk.Found.Count);
        Assert.All(disk.Found, row => Assert.Equal(row.Location.StartsWith(@"C:\Users", StringComparison.Ordinal), row.CanRecycle));
        disk.Selected = SampleDisk.Find(SampleDisk.Tree, "Windows");
        Assert.True(disk.Selection!.IsLocked);
    }

    [AvaloniaFact]
    public void ProtectedFoldersAreReadOnlyAfterAYes()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        Assert.True(scene.Shell.Disk.CanReadProtected);
        scene.Shell.Disk.ReadProtectedCommand.Execute(null);
        scene.Shell.Dialog!.CancelCommand.Execute(null);
        Scene.Settle();
        Assert.Equal([false], scene.Disk.Scans);

        scene.Shell.Disk.ReadProtectedCommand.Execute(null);
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
        Assert.Equal([false, true], scene.Disk.Scans);
        Assert.False(scene.Shell.Disk.CanReadProtected);
    }

    [AvaloniaFact]
    public void WithoutTheRightToReadEverythingThePreviousResultStays()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        var disk = scene.Shell.Disk;
        var tree = disk.Tree;
        scene.Disk.CanReadProtected = false;
        disk.ReadProtectedCommand.Execute(null);
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
        Assert.Equal("The protected folders could not be read", scene.Shell.Dialog!.Title);
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Assert.True(disk is { IsReady: true, CanReadProtected: true });
        Assert.Same(tree, disk.Tree);
    }

    [AvaloniaFact]
    public void ASecondQuestionWaitsForTheFirstAnswer()
    {
        using var scene = new Scene();
        var first = new DialogViewModel("First", "", "Yes", "No");
        var second = new DialogViewModel("Second", "", "Yes", "No");
        var firstAnswer = scene.Shell.AskAsync(first);
        var secondAnswer = scene.Shell.AskAsync(second);
        Assert.Same(first, scene.Shell.Dialog);
        first.ConfirmCommand.Execute(null);
        Scene.Settle();
        Assert.Same(second, scene.Shell.Dialog);
        Assert.True(firstAnswer is { IsCompletedSuccessfully: true, Result: true });
        second.CancelCommand.Execute(null);
        Scene.Settle();
        Assert.Null(scene.Shell.Dialog);
        Assert.True(secondAnswer is { IsCompletedSuccessfully: true, Result: false });
    }

    [AvaloniaFact]
    public void EveryPageAlreadyOpenFollowsTheLanguage()
    {
        List<HashSet<string?>> expected = [];
        using (var french = new Scene(language: "fr"))
        {
            foreach (var item in french.Shell.Navigation)
            {
                french.GoTo(item.Page);
                expected.Add(TextsOf(french));
            }
        }

        using var scene = new Scene();
        foreach (var (item, texts) in scene.Shell.Navigation.Zip(expected))
        {
            ShintView.App.Theme.Texts.Current.Use("en");
            scene.GoTo(item.Page);
            ShintView.App.Theme.Texts.Current.Use("fr");
            Scene.Settle();
            Assert.Equal(texts, TextsOf(scene));
        }
    }

    [AvaloniaFact]
    public void TheListOfDisksFollowsThePcAndKeepsTheChoice()
    {
        using var scene = new Scene();
        var disk = scene.Shell.Disk;
        scene.Disk.Drives = [SampleDisk.Main with { Used = SampleDisk.Main.Used + 4096 }, new DiskDrive(@"E:\", "Key", 1, 2)];
        ShintView.App.Theme.Texts.Current.Use("fr");
        Assert.Equal(@"C:\", disk.SelectedDrive?.Drive.Root);
        scene.GoTo(disk);
        Assert.Equal([@"C:\", @"E:\"], disk.Drives.Select(choice => choice.Drive.Root));
        Assert.Equal(@"C:\", disk.SelectedDrive?.Drive.Root);

        disk.SelectedDrive = disk.Drives[1];
        scene.Disk.Drives = [SampleDisk.Main, new DiskDrive(@"D:\", "Photos", 1, 2)];
        disk.AnalyzeCommand.Execute(null);
        Scene.Settle();
        Assert.Empty(scene.Disk.ScannedRoots);
        Assert.Equal(PageState.Failed, disk.State);
    }

    [AvaloniaFact]
    public void ReadingEverythingConcernsTheChosenDisk()
    {
        using var scene = new Scene(disk: TwoDisks());
        var disk = scene.Shell.Disk;
        disk.SelectedDrive = disk.Drives[0];
        scene.ScanDisk();
        disk.SelectedDrive = disk.Drives[1];
        scene.ScanDisk();
        disk.ReadProtectedCommand.Execute(null);
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
        Assert.Equal([@"C:\", @"D:\", @"D:\"], scene.Disk.ScannedRoots);
    }

    [AvaloniaFact]
    public void AnotherDiskHidesTheResultAndTheFirstOneBringsItBack()
    {
        using var scene = new Scene(disk: TwoDisks());
        var disk = scene.Shell.Disk;
        disk.SelectedDrive = disk.Drives[0];
        scene.ScanDisk();
        var tree = disk.Tree;
        disk.Selected = SampleDisk.Find(tree!, "Users", "Camille", "Videos");
        disk.FilterIndex = (int)DiskFilter.Largest;
        Scene.Settle();

        disk.SelectedDrive = disk.Drives[1];
        Scene.Settle();
        Assert.True(disk is { IsEmpty: true, Tree: null, OffersFastScan: true, HasSelection: false, HasFound: false, FilterIndex: 0, CanReadProtected: false });
        Assert.Contains("Analyze", TextsOf(scene));
        Assert.DoesNotContain("Analyze again", TextsOf(scene));
        ShintView.App.Theme.Texts.Current.Use("fr");
        Assert.True(disk.IsEmpty);

        disk.SelectedDrive = disk.Drives[0];
        Scene.Settle();
        Assert.True(disk is { IsReady: true, HasSelection: false, HasFound: false, CanReadProtected: true });
        Assert.Same(tree, disk.Tree);
        Assert.Equal([@"C:\"], scene.Disk.ScannedRoots);
    }

    [AvaloniaFact]
    public void AnUnpluggedDiskTakesItsResultAway()
    {
        using var scene = new Scene(disk: TwoDisks());
        var disk = scene.Shell.Disk;
        disk.SelectedDrive = disk.Drives[1];
        scene.ScanDisk();
        scene.Disk.Drives = [SampleDisk.Main, new DiskDrive(@"D:\", "Other key", 5, 6)];
        scene.GoTo(scene.Shell.Home);
        scene.GoTo(disk);
        Assert.Equal(@"D:\", disk.SelectedDrive?.Drive.Root);
        Assert.True(disk.IsEmpty);
        scene.ScanDisk();
        scene.Disk.Drives = [SampleDisk.Main];
        scene.GoTo(scene.Shell.Home);
        scene.GoTo(disk);
        Assert.Equal(@"C:\", disk.SelectedDrive?.Drive.Root);
        Assert.True(disk is { IsEmpty: true, Tree: null });
    }

    [AvaloniaFact]
    public void AFileMovedWhileAnotherDiskIsShownIsGoneWhenTheResultComesBack()
    {
        const string File = @"C:\Users\Camille\Videos\Vacances Bretagne 2024.mp4";
        using var scene = new Scene(disk: TwoDisks());
        var disk = scene.Shell.Disk;
        disk.SelectedDrive = disk.Drives[0];
        scene.ScanDisk();
        scene.Disk.PendingRecycle = new TaskCompletionSource();
        disk.Selected = disk.Tree!.Find(File);
        disk.RecycleCommand.Execute(null);
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        disk.SelectedDrive = disk.Drives[1];
        scene.Disk.PendingRecycle.SetResult();
        Scene.Settle();
        Assert.True(disk.IsEmpty);
        disk.SelectedDrive = disk.Drives[0];
        Assert.Null(disk.Tree!.Find(File));
    }

    [AvaloniaFact]
    public void ALongMoveIsShownAndNeverTouchesANewerAnalysis()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        var disk = scene.Shell.Disk;
        var file = SampleDisk.Find(disk.Tree!, "Users", "Camille", "Videos", "Vacances Bretagne 2024.mp4");
        scene.Disk.PendingRecycle = new TaskCompletionSource();
        disk.Selected = file;
        disk.RecycleCommand.Execute(null);
        var scan = new TaskCompletionSource<DiskTree>();
        scene.Disk.PendingScan = scan;
        disk.AnalyzeCommand.Execute(null);
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
        Assert.True(disk.IsMoving);
        Assert.False(disk.AnalyzeCommand.CanExecute(null));
        var newer = new DiskTreeBuilder(@"C:\").Build();
        scan.SetResult(newer);
        Scene.Settle();
        Assert.Contains("Checking, then moving to the Recycle Bin…", TextsOf(scene));
        scene.Disk.PendingRecycle.SetResult();
        Scene.Settle();
        Assert.False(disk.IsMoving);
        Assert.Same(newer, disk.Tree);
        Assert.Equal(0, disk.Revision);
    }

    [AvaloniaFact]
    public void MovingTheWidgetKeepsTheChangesNotYetSaved()
    {
        using var scene = new Scene();
        var editor = scene.Shell.Widget;
        editor.Rounding = 4;
        editor.StaysOnTop = true;
        scene.Shell.Preferences.WidgetPlace = scene.Shell.Preferences.WidgetPlace with { Corner = WidgetCorner.Free };
        Assert.Equal((4d, true, true), (editor.Rounding, editor.StaysOnTop, editor.IsFree));
        Assert.True(editor.HasChanges);
        editor.SaveCommand.Execute(null);
        Assert.Equal(4, scene.Shell.Preferences.Widget.Rounding);
        Assert.True(scene.Shell.Preferences.WidgetPlace is { StaysOnTop: true, Corner: WidgetCorner.Free });
    }

    [AvaloniaFact]
    public void NoDiskIsAnalyzedByItselfAndStopWorks()
    {
        using var scene = new Scene();
        scene.GoTo(scene.Shell.Disk);
        Assert.Empty(scene.Disk.Scans);
        scene.Disk.PendingScan = new TaskCompletionSource<DiskTree>();
        scene.Shell.Disk.AnalyzeCommand.Execute(null);
        Assert.True(scene.Shell.Disk.IsLoading);
        scene.Shell.Disk.StopCommand.Execute(null);
        Scene.Settle();
        Assert.True(scene.Shell.Disk.IsEmpty);
    }

    [AvaloniaFact]
    public void ADiskIsChosenAloneOnlyWhenThereIsOne()
    {
        using var one = new Scene();
        Assert.NotNull(one.Shell.Disk.SelectedDrive);
        using var two = new Scene(disk: new SampleDiskActions(SampleDisk.Main, new DiskDrive(@"D:\", "Photos", 1, 2)));
        Assert.Null(two.Shell.Disk.SelectedDrive);
        Assert.False(two.Shell.Disk.AnalyzeCommand.CanExecute(null));
    }

    [AvaloniaFact]
    public void TheTenthAnalysisInAMinuteSuggestsTheLastResult()
    {
        using var scene = new Scene();
        for (var scan = 1; scan <= 10; scan++)
        {
            Assert.False(scene.Shell.Disk.SuggestsLastResult);
            scene.ScanDisk();
        }

        Assert.True(scene.Shell.Disk.SuggestsLastResult);
        scene.Shell.Disk.UseLastResultCommand.Execute(null);
        Assert.False(scene.Shell.Disk.SuggestsLastResult);
        Assert.True(scene.Shell.Disk.IsReady);
    }

    [AvaloniaFact]
    public void WidgetChangesAreSavedCancelledOrReset()
    {
        using var scene = new Scene();
        scene.GoTo(scene.Shell.Widget);
        var editor = scene.Shell.Widget;
        Assert.False(editor.SaveCommand.CanExecute(null));

        editor.Rounding = 0;
        editor.CancelCommand.Execute(null);
        Assert.Equal(WidgetStyle.Default.Rounding, editor.Rounding);

        editor.Rounding = 4;
        editor.SaveCommand.Execute(null);
        Assert.Equal(4, scene.Shell.Preferences.Widget.Rounding);
        Assert.False(editor.HasChanges);

        editor.ResetCommand.Execute(null);
        Assert.True(editor.HasChanges);
        editor.SaveCommand.Execute(null);
        Assert.Equal(WidgetStyle.Default.Rounding, scene.Shell.Preferences.Widget.Rounding);
    }

    [AvaloniaFact]
    public void WidgetValuesAreMovedByDraggingOrWithTheArrows()
    {
        using var scene = new Scene();
        scene.GoTo(scene.Shell.Widget);
        var editor = scene.Shell.Widget;
        var grip = Find<Border>(scene, border =>
            border.Classes.Contains("grip") && border.DataContext is WidgetValueRow { Measure: Measure.Processor });
        var start = Center(scene, grip);
        scene.Window.MouseDown(start, MouseButton.Left);
        scene.Window.MouseMove(start + new Vector(0, 85));
        scene.Window.MouseUp(start + new Vector(0, 85), MouseButton.Left);
        Scene.Settle();
        Assert.Equal([Measure.Memory, Measure.Graphics, Measure.Processor, Measure.Disk], editor.Values.Select(row => row.Measure));

        editor.MoveUpCommand.Execute(editor.Values[2]);
        Assert.Equal([Measure.Memory, Measure.Processor, Measure.Graphics, Measure.Disk], editor.Draft.Values.Select(value => value.Measure));
        Assert.Equal(["RAM", "CPU", "GPU", "Disk C:"], editor.Preview.Lines.Select(line => line.Measure.ShortName));
    }

    [AvaloniaFact]
    public void UnreadableWidgetColorsAreReportedAndRepaired()
    {
        using var scene = new Scene();
        var editor = scene.Shell.Widget;
        editor.Background.Selected = WidgetEditorViewModel.Backgrounds[1];
        Assert.False(editor.IsHardToRead);
        editor.TextColor.Selected = WidgetEditorViewModel.TextColors[4];
        Assert.True(editor.IsHardToRead);
        editor.FixColorsCommand.Execute(null);
        Assert.False(editor.IsHardToRead);
    }

    [AvaloniaFact]
    public void AnyColorCanBeChosenByCodeOrInThePalette()
    {
        using var scene = new Scene();
        var editor = scene.Shell.Widget;
        editor.Background.Code = "12abef";
        Assert.Equal("#12ABEF", editor.Draft.Background);
        Assert.True(editor.Background.IsFree);

        editor.Background.Code = "#12";
        Assert.True(editor.Background.IsCodeWrong);
        Assert.Equal("#12ABEF", editor.Draft.Background);

        editor.Background.Pick(0, 1, 1);
        Assert.Equal("#FF0000", editor.Draft.Background);
        Assert.False(editor.Background.IsCodeWrong);
        editor.Background.Hue = 120;
        Assert.Equal("#00FF00", editor.Background.Code);

        editor.Bars.Code = "#8866AA";
        editor.SaveCommand.Execute(null);
        Assert.Equal(("#00FF00", "#8866AA"), (scene.Shell.Preferences.Widget.Background, scene.Shell.Preferences.Widget.Bars));
    }

    [AvaloniaFact]
    public void ThePaletteFollowsTheMouseAndTheKeyboard()
    {
        using var scene = new Scene();
        scene.GoTo(scene.Shell.Widget);
        var setting = scene.Shell.Widget.Background;
        var row = Find<ColorSettingView>(scene, view => view.DataContext == setting);
        var free = row.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "Free");
        Click(scene, free);
        var field = Assert.IsType<ColorField>(((Control)((Flyout)free.Flyout!).Content!).GetVisualDescendants().OfType<ColorField>().Single());
        var root = (Window)TopLevel.GetTopLevel(field)!;
        var corner = field.TranslatePoint(new Point(field.Bounds.Width - 1, 1), root)!.Value;
        root.MouseDown(corner, MouseButton.Left);
        root.MouseUp(corner, MouseButton.Left);
        Scene.Settle();
        Assert.InRange(setting.Shade.S, 0.98, 1);
        Assert.InRange(setting.Shade.V, 0.98, 1);
        root.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.None);
        Assert.InRange(setting.Shade.V, 0.96, 0.99);
        Assert.NotNull(scene.Shell.Widget.Draft.Background);
    }

    [AvaloniaFact]
    public void StylesAreKeptUnderTheirName()
    {
        using var scene = new Scene();
        var editor = scene.Shell.Widget;
        Assert.False(editor.KeepStyleCommand.CanExecute(null));
        editor.PatternIndex = (int)WidgetPattern.Dots;
        editor.StyleName = " Nuit ";
        editor.KeepStyleCommand.Execute(null);
        editor.ModelIndex = (int)WidgetModel.Numbers;
        editor.StyleName = "Jeu";
        editor.KeepStyleCommand.Execute(null);
        Assert.Equal(["Nuit", "Jeu"], scene.Shell.Preferences.SavedStyles.Select(style => style.Name));

        editor.UseStyleCommand.Execute(editor.SavedStyles[0]);
        Assert.Equal((WidgetModel.Normal, WidgetPattern.Dots), (editor.Draft.Model, editor.Draft.Pattern));
        Assert.Equal(WidgetStyle.Default, scene.Shell.Preferences.Widget);

        editor.StyleName = "Nuit";
        editor.Rounding = 0;
        editor.KeepStyleCommand.Execute(null);
        Assert.Equal(2, editor.SavedStyles.Count);
        editor.DeleteStyleCommand.Execute(editor.SavedStyles.Single(style => style.Name == "Jeu"));
        Assert.Equal(0, Assert.Single(editor.SavedStyles).Style.Rounding);
    }

    [AvaloniaFact]
    public void StayingOnTopLetsClicksThroughUnlessTheUserRefuses()
    {
        using var scene = new Scene();
        var editor = scene.Shell.Widget;
        Assert.False(editor.StaysOnTop || editor.PassesClicks);
        editor.StaysOnTop = true;
        Assert.True(editor.PassesClicks);
        editor.PassesClicks = false;
        editor.SaveCommand.Execute(null);
        var place = scene.Shell.Preferences.WidgetPlace;
        Assert.Equal((true, false), (place.StaysOnTop, place.PassesClicks));
    }

    [AvaloniaFact]
    public void DigitsTakeTheStateColorOnlyWhenAsked()
    {
        var style = WidgetStyle.Default with { Model = WidgetModel.Numbers };
        var widget = new WidgetViewModel(style, MeasureThresholds.Defaults);
        widget.Show(SamplePc.High.Snapshot, SamplePc.High.Verdict, null, []);
        Assert.All(widget.Lines, line => Assert.True(line.AreDigitsColored));
        Assert.Contains(widget.Lines, line => line.Measure.HasAlert);

        widget.Style = style with { ColorsOnlyAlerts = true };
        Assert.All(widget.Lines, line => Assert.Equal(line.Measure.HasAlert, line.AreDigitsColored));
    }

    [AvaloniaFact]
    public void TheAlertIconIsInLineWithItsDigitsInEveryFont()
    {
        using var scene = new Scene();
        string[] fonts = ["Segoe UI", "Impact", "Consolas", "Georgia", "DejaVu Sans", "DejaVu Serif"];
        var installed = fonts.Intersect(FontManager.Current.SystemFonts.Select(family => family.Name)).ToArray();
        Assert.NotEmpty(installed);
        Assert.All([WidgetStyle.DefaultFont, .. installed], CheckTheAlertIcon);
    }

    private static void CheckTheAlertIcon(string font)
    {
        var style = WidgetStyle.Default with { Model = WidgetModel.Numbers, IsColumn = true, Font = font, Scale = 2 };
        var widget = new WidgetViewModel(style, MeasureThresholds.Defaults);
        widget.Show(SamplePc.High.Snapshot, SamplePc.High.Verdict, null, []);
        var view = new WidgetView { DataContext = widget };
        var window = new Window { Content = view, Width = 600, Height = 400 };
        window.Show();
        Scene.Settle();

        var texts = view.GetVisualDescendants().OfType<OutlinedText>().ToArray();
        var digits = texts.Where(text => Grid.GetColumn(text) == 2).ToArray();
        Assert.Single(digits.Select(text => text.TranslatePoint(default, view)!.Value.X).Distinct());

        var icon = view.GetVisualDescendants().OfType<StateIcon>().Single(icon => icon.IsEffectivelyVisible);
        var alert = digits.Single(text => ReferenceEquals(text.DataContext, icon.DataContext));
        using var stream = new MemoryStream();
        using (var frame = window.CaptureRenderedFrame())
        {
            frame!.Save(stream, PngBitmapEncoderOptions.Default);
        }

        using var picture = SKBitmap.Decode(stream.ToArray());
        Assert.InRange(Math.Abs(MiddleOf(icon) - MiddleOf(alert)), 0, 1);
        window.Close();

        double MiddleOf(Visual part)
        {
            var area = part.GetTransformedBounds()!.Value;
            var place = area.Bounds.TransformToAABB(area.Transform);
            var ink = Assert.IsType<ISolidColorBrush>(alert.Foreground, exactMatch: false).Color;
            var rows = Enumerable.Range((int)place.Top, (int)place.Height)
                .Where(y => Enumerable.Range((int)place.Left, (int)place.Width).Any(x => IsNear(picture.GetPixel(x, y), ink))).ToArray();
            return (rows[0] + rows[^1]) / 2.0;
        }

        static bool IsNear(SKColor seen, Color ink) =>
            Math.Abs(seen.Red - ink.R) + Math.Abs(seen.Green - ink.G) + Math.Abs(seen.Blue - ink.B) < 60;
    }

    [AvaloniaFact]
    public void NoBackgroundRemovesTheFrameAndTheSettingsThatNoLongerServe()
    {
        using var scene = new Scene();
        var editor = scene.Shell.Widget;
        scene.GoTo(editor);
        foreach (var model in new[] { WidgetModel.Mini, WidgetModel.Normal, WidgetModel.Complete })
        {
            editor.ModelIndex = (int)model;
            editor.PatternIndex = (int)WidgetPattern.Dots;
            editor.HasNoBackground = true;
            Scene.Settle();
            var frame = scene.Window.GetVisualDescendants().OfType<WidgetView>().Single().GetVisualDescendants().OfType<Border>()
                .Single(border => border.Name == "Frame");
            Assert.Equal((Colors.Transparent, default), (((ISolidColorBrush)frame.Background!).Color, frame.BorderThickness));
            Assert.False(editor.HasBackground || editor.HasPattern || editor.IsHardToRead);
            editor.HasNoBackground = false;
            Scene.Settle();
            Assert.NotEqual(default, frame.BorderThickness);
            Assert.True(editor.HasBackground && editor.HasPattern);
        }

        editor.HasNoBackground = true;
        editor.SaveCommand.Execute(null);
        Assert.True(scene.Shell.Preferences.Widget.HasNoBackground);
    }

    [AvaloniaFact]
    public void ThresholdsStayInOrder()
    {
        using var scene = new Scene();
        var memory = scene.Shell.Settings.Thresholds.Rows.Single(row => row.Measure == Measure.Memory);
        memory.Watch = 99;
        Assert.Equal(79, memory.Watch);
        memory.Critical = 10;
        Assert.Equal(81, memory.Critical);
        Assert.Equal(79, scene.Shell.Preferences.Thresholds.Single(value => value.Measure == Measure.Memory).Watch!.Percent);
    }

    [AvaloniaFact]
    public void ASoundIsPlayedAtTheChosenVolume()
    {
        using var scene = new Scene();
        var settings = scene.Shell.Settings;
        scene.Shell.Preferences.Volume = 25;
        settings.PlayCommand.Execute(settings.CriticalSound);
        settings.PlayCommand.Execute(settings.SoundChoices.Single(choice => choice.Value == AlertSound.None));
        Assert.Equal([(AlertSound.LowTwice, 25)], scene.Sounds.Played);
    }

    [AvaloniaFact]
    public async Task ANewVersionIsOnlySearchedAndInstalledWithAgreement()
    {
        using var scene = new Scene();
        var update = scene.Shell.Update;
        scene.Updates.Newer = "0.2.0";
        await update.LookAsync();
        Assert.Equal(0, scene.Updates.Looks);
        Assert.False(update.IsVisible);

        scene.Shell.Preferences.LooksForUpdates = true;
        Assert.Equal((1, "Version 0.2.0 is available."), (scene.Updates.Looks, update.Message));
        Assert.Null(scene.Updates.Progress);

        update.InstallCommand.Execute(null);
        scene.Updates.Progress!.Report(42);
        Scene.Settle();
        Assert.Equal("Downloading: 42%", update.Message);
        scene.Updates.Install.SetResult(false);
        Scene.Settle();
        Assert.Equal("The download did not finish. Check your connection.", update.Message);

        scene.Updates.Newer = "0.3.0";
        _ = update.LookAsync();
        Assert.Equal("Version 0.3.0 is available.", update.Message);

        scene.Shell.Preferences.LooksForUpdates = false;
        Assert.False(update.IsVisible);
        Assert.Equal(2, scene.Updates.Looks);
    }

    [AvaloniaFact]
    public void AnAnswerThatComesAfterARefusalIsIgnored()
    {
        using var scene = new Scene();
        var (preferences, update) = (scene.Shell.Preferences, scene.Shell.Update);
        scene.Updates.Newer = "0.2.0";
        scene.Updates.PendingLook = new TaskCompletionSource();
        preferences.LooksForUpdates = true;
        preferences.LooksForUpdates = false;
        scene.Updates.PendingLook.SetResult();
        Scene.Settle();
        Assert.Equal(1, scene.Updates.Looks);
        Assert.False(update.IsVisible);
    }

    [AvaloniaFact]
    public void ARefusalDuringTheDownloadStopsTheInstallation()
    {
        using var scene = new Scene();
        var (preferences, update) = (scene.Shell.Preferences, scene.Shell.Update);
        scene.Updates.Newer = "0.2.0";
        preferences.LooksForUpdates = true;
        update.InstallCommand.Execute(null);
        Assert.False(scene.Updates.Refusal.IsCancellationRequested);
        preferences.LooksForUpdates = false;
        Assert.True(scene.Updates.Refusal.IsCancellationRequested);
        preferences.LooksForUpdates = true;
        scene.Updates.Install.SetResult(false);
        Scene.Settle();
        Assert.False(update.HasFailed);
        preferences.LooksForUpdates = false;
        Assert.False(update.IsVisible);
    }

    [AvaloniaTheory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public void TickedBoxesAreNeutralLikeTheMainButton(string theme)
    {
        using var scene = new Scene(new Avalonia.Styling.ThemeVariant(theme, null));
        foreach (var page in (PageViewModel[])[scene.Shell.Widget, scene.Shell.Settings])
        {
            scene.GoTo(page);
            var parts = scene.Window.GetVisualDescendants().OfType<CheckBox>()
                .Where(box => box is { IsChecked: true, IsEffectivelyVisible: true })
                .SelectMany(box => box.GetVisualDescendants().OfType<Border>().Where(border => border.Name is "Box" or "Track"))
                .ToArray();
            Assert.NotEmpty(parts);
            scene.Window.TryFindResource("Ink", scene.Window.ActualThemeVariant, out var ink);
            Assert.All(parts, part => Assert.Equal(ink, part.Background));
        }
    }

    [AvaloniaFact]
    public void LivingRowsStayInPlaceUnderThePointer()
    {
        using var scene = new Scene();
        var programs = scene.Shell.Programs;
        scene.GoTo(programs);
        var (first, second) = (programs.Slots[0], programs.Slots[1]);
        ProgramUsage[] changed = [.. scene.State.Programs.Select(program => program.Id == second.Key
            ? program with { Processes = [new ProcessUsage("grown", 1, 1L << 40, 0)] }
            : program)];

        scene.Window.MouseMove(Center(scene, scene.Window.GetVisualDescendants().OfType<ListBoxItem>().Last(row => row.DataContext is ProgramSlot)));
        Scene.Settle();
        programs.Show(changed);
        Assert.Same(first, programs.Slots[0]);
        Assert.Contains("1", second.Content.Memory, StringComparison.Ordinal);

        scene.Window.MouseMove(new Point(4, 4));
        Scene.Settle();
        programs.Show(changed);
        Assert.Same(second, programs.Slots[0]);
        Assert.Same(first, programs.Slots[1]);
    }

    [AvaloniaFact]
    public void HistoryZoomsAndMovesInsideTheLastHour()
    {
        using var scene = new Scene();
        scene.Shell.Home.ToggleDetailsCommand.Execute(null);
        var history = scene.Shell.Home.History;
        Assert.False(history.EarlierCommand.CanExecute(null));
        history.ZoomIndex = 2;
        Assert.False(history.LaterCommand.CanExecute(null));
        history.EarlierCommand.Execute(null);
        Assert.Equal(SamplePc.Now.AddMinutes(-1).ToString("T", Texts.Current.Culture), history.End);
        history.LaterCommand.Execute(null);
        Assert.Equal("Now", history.End);
    }

    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void EveryPageIsReachableWithTheKeyboard(int page)
    {
        using var scene = new Scene();
        scene.Shell.Current = scene.Shell.Navigation[page];
        Scene.Settle();
        if (scene.Shell.Current.Page == scene.Shell.Disk)
        {
            scene.ScanDisk();
        }

        var expected = scene.Window.GetVisualDescendants().OfType<Button>()
            .Where(button => button is { Focusable: true, IsEffectivelyVisible: true, IsEffectivelyEnabled: true })
            .Where(button => button.FindAncestorOfType<ListBoxItem>() is null && button.FindAncestorOfType<ScrollBar>() is null)
            .Where(button => button.TemplatedParent is null)
            .ToHashSet();
        var reached = new HashSet<object>();
        for (var step = 0; step < 80; step++)
        {
            Press(scene, PhysicalKey.Tab);
            if (scene.Window.FocusManager?.GetFocusedElement() is { } focused && !reached.Add(focused) && step > 60)
            {
                break;
            }
        }

        Assert.NotEmpty(reached);
        Assert.All(expected, button => Assert.Contains(button, reached));
    }

    private static Button CloseButton(Scene scene, string program) => Find<Button>(scene, button =>
        button.DataContext is ProgramRow { CanClose: true } row && row.Id == program && button.Content as string == "Close");

    private static T Find<T>(Scene scene, Func<T, bool> matches)
        where T : Control =>
        scene.Window.GetVisualDescendants().OfType<T>().First(control => control.IsEffectivelyVisible && matches(control));

    private static bool TextIn(Control control, string text) =>
        control.GetVisualDescendants().OfType<TextBlock>().Any(block => block.Text == text);

    private static HashSet<string?> TextsOf(Scene scene) =>
    [
        .. scene.Window.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text),
    ];

    private static Point Center(Scene scene, Control control) =>
        control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), scene.Window)!.Value;

    private static SampleDiskActions TwoDisks() => new(
        SampleDisk.Main, new DiskDrive(@"D:\", "Photos", SampleDisk.Main.Used, SampleDisk.Main.Total - 1));

    private static void Click(Scene scene, Control control) => ClickPoint(scene, Center(scene, control));

    private static void ClickAt(Scene scene, Control control, TileBounds bounds) => ClickPoint(
        scene,
        control.TranslatePoint(new Point(bounds.X + (bounds.Width / 2), bounds.Y + (bounds.Height / 2)), scene.Window)!.Value);

    private static void ClickPoint(Scene scene, Point point)
    {
        scene.Window.MouseDown(point, MouseButton.Left);
        scene.Window.MouseUp(point, MouseButton.Left);
        Scene.Settle();
    }

    private static void Press(Scene scene, PhysicalKey key)
    {
        scene.Window.KeyPressQwerty(key, RawInputModifiers.None);
        scene.Window.KeyReleaseQwerty(key, RawInputModifiers.None);
        Scene.Settle();
    }
}
