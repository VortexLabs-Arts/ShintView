using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using ShintView.App.Controls;
using ShintView.App.ViewModels;
using ShintView.App.Views;
using ShintView.Core.Services;
using ShintView.Core.Settings;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Screens;

public sealed class DiskPageTests
{
    private const long Gigabyte = 1L << 30;

    [AvaloniaFact]
    public void TheSpaceIsWrittenBeforeAnyAnalysis()
    {
        using var scene = new Scene(disk: new SampleDiskActions { Drives = [new DiskDrive(@"C:\", "Windows", 50 * Gigabyte, 100 * Gigabyte)] });
        scene.GoTo(scene.Shell.Disk);
        Assert.Empty(scene.Disk.Scans);
        var drive = scene.Shell.Disk.SelectedDrive!;
        Assert.Equal(["50 GB (50%)", "50 GB (50%)", "100 GB"], new[] { drive.Used, drive.Free, drive.Total }.Select(Simple));
        Assert.Equal(50, Find<MeterBar>(scene, "Space").Percent);
        Assert.All(["50 GB (50%)", "100 GB"], text => Assert.Contains(
            scene.Window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsEffectivelyVisible && Simple(block.Text ?? "") == text));
    }

    [AvaloniaTheory]
    [InlineData(999, "100 GB (99%)", "1%")]
    [InlineData(1000, "100 GB (100%)", "0%")]
    [InlineData(1, "0.1 GB (1%)", "99%")]
    public void AnAlmostFullDriveIsNeverCalledFull(int thousandths, string used, string free)
    {
        using var scene = new Scene(disk: new SampleDiskActions { Drives = [new DiskDrive(@"C:\", "Windows", thousandths * Gigabyte / 10, 100 * Gigabyte)] });
        var drive = scene.Shell.Disk.SelectedDrive!;
        Assert.EndsWith(used[used.IndexOf('(', StringComparison.Ordinal)..], drive.Used, StringComparison.Ordinal);
        Assert.EndsWith($"({free})", drive.Free, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void TheSplitterSharesTheRoomAndItIsKept()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        var map = Find<DiskMap>(scene, "Map");
        var before = map.Bounds.Width;
        var splitter = Find<GridSplitter>(scene, "Splitter");
        var start = splitter.TranslatePoint(new Point(8, splitter.Bounds.Height / 2), scene.Window)!.Value;
        scene.Window.MouseDown(start, MouseButton.Left);
        scene.Window.MouseMove(start - new Point(60, 0));
        scene.Window.MouseMove(start - new Point(120, 0));
        scene.Window.MouseUp(start - new Point(120, 0), MouseButton.Left);
        Scene.Settle();
        Assert.Equal(before - 120, map.Bounds.Width, 2d);
        var kept = scene.Shell.Preferences.ToSettings().DiskMapShare;
        Assert.InRange(kept, 0.3, 0.55);

        splitter.Focus(NavigationMethod.Tab);
        scene.Window.KeyPressQwerty(PhysicalKey.ArrowRight, RawInputModifiers.None);
        Scene.Settle();
        Assert.True(scene.Shell.Preferences.DiskMapShare > kept);
    }

    [AvaloniaFact]
    public void EachPaneTakesTheWholeWidthThenGivesItBack()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        var page = scene.Shell.Disk;
        var map = Find<DiskMap>(scene, "Map");
        var (width, height) = (map.Bounds.Width, map.Bounds.Height);
        page.EnlargeMapCommand.Execute(null);
        Scene.Settle();
        Assert.True(map.Bounds.Width > width * 1.5 && map.Bounds.Height > height + 60, $"{width}x{height} then {map.Bounds}");
        Assert.Equal(DiskPane.Map, scene.Shell.Preferences.ToSettings().EnlargedDiskPane);

        page.EnlargeFoldersCommand.Execute(null);
        Scene.Settle();
        Assert.False(map.IsEffectivelyVisible);
        Assert.True(Find<ListBox>(scene, "Tree").Bounds.Width > width * 1.5);

        page.EnlargeFoldersCommand.Execute(null);
        Scene.Settle();
        Assert.Equal((width, height), (map.Bounds.Width, map.Bounds.Height));
    }

    [AvaloniaFact]
    public void AnEnlargedPaneNeverHidesTheSearchOfTheOtherLists()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        scene.Shell.Disk.EnlargeMapCommand.Execute(null);
        scene.Shell.Disk.FilterIndex = 1;
        Scene.Settle();
        Assert.True(Find<TextBox>(scene, "SearchBox").IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public void TheSplitterHasANameForScreenReaders()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        Assert.Equal("Share the space between the map and the folders", AutomationProperties.GetName(Find<GridSplitter>(scene, "Splitter")));
    }

    private static string Simple(string text) => text.Replace((char)160, (char)32).Replace((char)8239, (char)32);

    private static T Find<T>(Scene scene, string name)
        where T : Control =>
        scene.Window.GetVisualDescendants().OfType<DiskView>().Single().GetVisualDescendants().OfType<T>().Single(control => control.Name == name);
}
