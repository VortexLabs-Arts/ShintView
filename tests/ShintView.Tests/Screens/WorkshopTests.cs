using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.VisualTree;
using ShintView.App.ViewModels;
using ShintView.App.Views;
using ShintView.Core.Hardware;
using ShintView.Core.Widgets;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Screens;

public sealed class WorkshopTests
{
    [AvaloniaFact]
    public void AWidgetReachesTheDesktopInFourClicks()
    {
        using var scene = new Scene();
        var clicks = 0;
        Click(scene.Window.GetVisualDescendants().OfType<ListBoxItem>().Single(item => item.DataContext is NavigationItem { Page: WidgetEditorViewModel }));
        Click(ButtonFor(scene.Shell.Widget.CreateCommand));
        Click(scene.Window.GetVisualDescendants().OfType<Button>().First(button => button.DataContext is WidgetTemplate));
        Click(ButtonFor(scene.Shell.Workshop!.UseCommand));

        Assert.Equal(4, clicks);
        Assert.Null(scene.Shell.Workshop);
        Assert.Equal(WidgetModel.Created, scene.Shell.Preferences.Widget.Model);
        Assert.Null(scene.Shell.Preferences.WorkInProgress);

        void Click(Control control)
        {
            var center = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), scene.Window)!.Value;
            scene.Window.MouseDown(center, MouseButton.Left);
            scene.Window.MouseUp(center, MouseButton.Left);
            Scene.Settle();
            clicks++;
        }

        Button ButtonFor(object command) => scene.Window.GetVisualDescendants().OfType<Button>()
            .Single(button => ReferenceEquals(button.Command, command) && button.IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public void ABlockIsMovedWithOneUndoPerGesture()
    {
        using var scene = new Scene();
        var workshop = Start(scene);
        var board = Board(scene);
        workshop.ShowsGrid = false;
        var before = workshop.Design.Find(1)!.Area;
        var start = OnScreen(scene, board, new Point(before.X + 48, before.Y + 2));
        scene.Window.MouseDown(start, MouseButton.Left);
        scene.Window.MouseMove(start + new Vector(30, 10));
        scene.Window.MouseMove(start + new Vector(75, 0));
        scene.Window.MouseUp(start + new Vector(75, 0), MouseButton.Left);

        Assert.Equal(1, workshop.SelectedId);
        Assert.InRange(workshop.Selected!.Area.X, before.X + 20, before.X + 40);
        Assert.Empty(workshop.Guides);
        workshop.UndoCommand.Execute(null);
        Assert.Equal(before, workshop.Design.Find(1)!.Area);
        Assert.False(workshop.UndoCommand.CanExecute(null));
        workshop.RedoCommand.Execute(null);
        Assert.NotEqual(before, workshop.Design.Find(1)!.Area);
    }

    [AvaloniaFact]
    public void ACornerStretchesTheBlock()
    {
        using var scene = new Scene();
        var workshop = Start(scene);
        workshop.Select(1);
        Scene.Settle();
        var area = workshop.Selected!.Area;
        var corner = OnScreen(scene, Board(scene), new Point(area.Right, area.Bottom)) + new Vector(3, 3);
        scene.Window.MouseDown(corner, MouseButton.Left);
        scene.Window.MouseMove(corner - new Vector(60, 60));
        scene.Window.MouseUp(corner - new Vector(60, 60), MouseButton.Left);
        Assert.InRange(workshop.Selected.Area.Width, area.Width - 40, area.Width - 10);
        Assert.Equal((area.X, area.Y), (workshop.Selected.Area.X, workshop.Selected.Area.Y));
    }

    [AvaloniaFact]
    public void ANewBlockIsDraggedFromTheList()
    {
        using var scene = new Scene();
        var workshop = scene.OpenWorkshop();
        workshop.StartEmptyCommand.Execute(null);
        Scene.Settle();
        var tool = scene.Window.GetVisualDescendants().OfType<Button>().Single(button => button.DataContext is BlockTool { Kind: BlockKind.Ring });
        var from = tool.TranslatePoint(new Point(20, 20), scene.Window)!.Value;
        var to = OnScreen(scene, Board(scene), new Point(120, 80));
        scene.Window.MouseDown(from, MouseButton.Left);
        scene.Window.MouseMove(from + new Vector(20, 0));
        scene.Window.MouseMove(to);
        scene.Window.MouseUp(to, MouseButton.Left);
        Scene.Settle();

        var block = Assert.Single(workshop.Design.Blocks);
        Assert.Equal(BlockKind.Ring, block.Kind);
        Assert.Equal(new Point(120, 80), new Rect(block.Area.X, block.Area.Y, block.Area.Width, block.Area.Height).Center);
    }

    [AvaloniaFact]
    public void EverythingWorksWithTheKeyboard()
    {
        using var scene = new Scene();
        var workshop = Start(scene);
        workshop.ShowsGrid = false;
        workshop.Select(1);
        Board(scene).Focus();
        var area = workshop.Selected!.Area;

        Press(PhysicalKey.ArrowRight);
        Press(PhysicalKey.ArrowRight);
        Press(PhysicalKey.ArrowDown);
        Press(PhysicalKey.ArrowLeft, RawInputModifiers.Shift);
        Assert.Equal(new BlockArea(area.X + 2, area.Y + 1, area.Width - 1, area.Height), workshop.Selected.Area);

        Press(PhysicalKey.Z, RawInputModifiers.Control);
        Assert.Equal(area, workshop.Selected.Area);
        Press(PhysicalKey.Y, RawInputModifiers.Control);
        Assert.NotEqual(area, workshop.Selected.Area);

        var count = workshop.Design.Blocks.Count;
        Press(PhysicalKey.D, RawInputModifiers.Control);
        Assert.Equal(count + 1, workshop.Design.Blocks.Count);
        Press(PhysicalKey.Delete);
        Assert.Equal(count, workshop.Design.Blocks.Count);
        Assert.False(workshop.HasSelection);

        void Press(PhysicalKey key, RawInputModifiers modifiers = RawInputModifiers.None)
        {
            scene.Window.KeyPressQwerty(key, modifiers);
            scene.Window.KeyReleaseQwerty(key, modifiers);
            Scene.Settle();
        }
    }

    [AvaloniaFact]
    public void TheWorkInProgressSurvivesAndIsReplacedOnlyAfterAYes()
    {
        using var scene = new Scene();
        var workshop = Start(scene);
        Assert.Null(scene.Shell.Preferences.WorkInProgress);
        workshop.Add(BlockKind.Icon);
        var kept = scene.Shell.Preferences.WorkInProgress!;
        Assert.True(kept.LooksLike(workshop.Style));
        workshop.LeaveCommand.Execute(null);

        var again = scene.OpenWorkshop();
        again.ChooseCommand.Execute(again.Templates[2]);
        scene.Shell.Dialog!.CancelCommand.Execute(null);
        Scene.Settle();
        Assert.False(again.IsEditing);
        again.ContinueCommand.Execute(null);
        Assert.True(kept.LooksLike(again.Style));
    }

    [AvaloniaFact]
    public void AnUnreadableTextIsReportedAndRepaired()
    {
        using var scene = new Scene();
        var workshop = Start(scene);
        Assert.All(workshop.Templates, template => Assert.True(App.Theme.WidgetColors.AreReadable(template.Style)));
        workshop.Edit(workshop.Design.Find(2)! with { Color = App.Theme.WidgetColors.Named("Widget.Black") });
        workshop.Change(workshop.Style with { Background = App.Theme.WidgetColors.Named("Widget.Navy") });
        Assert.True(workshop.IsHardToRead);
        workshop.FixColorsCommand.Execute(null);
        Assert.False(workshop.IsHardToRead);
    }

    [AvaloniaFact]
    public void TheLimitIsSaid()
    {
        using var scene = new Scene();
        var workshop = Start(scene);
        while (workshop.Add(BlockKind.Bar) is not null)
        {
        }

        Assert.Equal(WidgetDesign.MaximumBlocks, workshop.Design.Blocks.Count);
        Assert.Contains("30", workshop.Message, StringComparison.Ordinal);
        workshop.DuplicateCommand.Execute(null);
        Assert.Equal(WidgetDesign.MaximumBlocks, workshop.Design.Blocks.Count);
    }

    [AvaloniaFact]
    public void AnImportedModelIsOpenedAndADamagedOneChangesNothing()
    {
        using var scene = new Scene();
        var workshop = Start(scene);
        var file = workshop.Export();
        workshop.LeaveCommand.Execute(null);
        var other = scene.OpenWorkshop();
        other.Import(file[..^20]);
        Assert.False(other.IsEditing);
        Assert.NotEmpty(other.Message);
        other.Import(file);
        Assert.True(other.IsEditing);
        Assert.Equal(file, other.Export());
    }

    [AvaloniaFact]
    public async Task OneFailingPartBlocksNothingAndTheSheetIsCopied()
    {
        using var scene = new Scene();
        scene.Hardware.Broken.Add(PartKind.Graphics);
        scene.GoTo(scene.Shell.Components);
        var rows = scene.Shell.Components.Rows;
        Assert.Equal("Not available", rows[(int)PartKind.Graphics].Sentence);
        Assert.Contains("Intel Core i7-13700K", rows[(int)PartKind.Processor].Sentence, StringComparison.Ordinal);

        var copy = scene.Window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "Copy");
        var center = copy.TranslatePoint(new Point(20, 10), scene.Window)!.Value;
        scene.Window.MouseDown(center, MouseButton.Left);
        scene.Window.MouseUp(center, MouseButton.Left);
        Scene.Settle();
        var text = await scene.Window.Clipboard!.TryGetTextAsync();
        Assert.Equal(scene.Shell.Components.Sheet, text);
        Assert.Contains("DDR5", text, StringComparison.Ordinal);
        Assert.True(scene.Shell.Components.WasCopied);
    }

    [AvaloniaFact]
    public void ARefusedCopyIsSaid()
    {
        using var scene = new Scene();
        scene.GoTo(scene.Shell.Components);
        _ = scene.Shell.Components.CopyAsync(_ => throw new InvalidOperationException("The clipboard is busy"));
        Assert.False(scene.Shell.Components.WasCopied);
        Assert.Equal("Copy failed, try again", scene.Shell.Components.CopyText);
    }

    private static WorkshopViewModel Start(Scene scene)
    {
        var workshop = scene.OpenWorkshop();
        workshop.ChooseCommand.Execute(workshop.Templates[0]);
        Scene.Settle();
        return workshop;
    }

    private static WorkshopBoard Board(Scene scene) => scene.Window.GetVisualDescendants().OfType<WorkshopBoard>().Single();

    private static Point OnScreen(Scene scene, WorkshopBoard board, Point design)
    {
        var size = scene.Shell.Workshop!.Design;
        var corner = new Point(
            (board.Bounds.Width - (size.Width * board.ZoomFactor)) / 2, (board.Bounds.Height - (size.Height * board.ZoomFactor)) / 2);
        return board.TranslatePoint(corner + (design * board.ZoomFactor), scene.Window)!.Value;
    }
}
