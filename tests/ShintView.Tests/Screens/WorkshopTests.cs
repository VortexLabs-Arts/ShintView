using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.VisualTree;
using ShintView.App.ViewModels;
using ShintView.App.Views;
using ShintView.Core.Alerts;
using ShintView.Core.Hardware;
using ShintView.Core.Measures;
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
            WorkshopTests.Click(scene, control);
            clicks++;
        }

        Button ButtonFor(object command) => Shown<Button>(scene, button => ReferenceEquals(button.Command, command));
    }

    [AvaloniaFact]
    public void ACatalogueWidgetTakesFourClicksInTheWorkshop()
    {
        using var scene = new Scene();
        var workshop = scene.OpenWorkshop();
        Click(scene, Shown<Button>(scene, button => ReferenceEquals(button.Command, workshop.StartEmptyCommand)));
        Click(scene, Shown<ListBoxItem>(scene, item => item.DataContext is ValueChoice { Value: PieceValue.Memory }));
        Click(scene, Shown<Button>(scene, button => button.DataContext is CataloguePiece { Piece.Look: PieceLook.Ring }));
        Click(scene, Shown<Button>(scene, button => ReferenceEquals(button.Command, workshop.UseCommand)));

        var piece = Assert.Single(scene.Shell.Preferences.Widget.Design!.Pieces);
        Assert.Equal((PieceValue.Memory, PieceLook.Ring), (piece.Value, piece.Look));
    }

    [AvaloniaTheory]
    [InlineData("en")]
    [InlineData("fr")]
    public void TheSmallStylePicturesHaveNoWordsButSayTheirName(string language)
    {
        using var scene = new Scene(language: language);
        var workshop = Start(scene);
        workshop.Select(1);
        workshop.PanelIndex = (int)WorkshopPanel.Piece;
        Scene.Settle();
        var looks = scene.Window.GetVisualDescendants().OfType<ListBoxItem>()
            .Where(item => item.DataContext is CataloguePiece && item.IsEffectivelyVisible).ToArray();
        Assert.Equal(workshop.Piece.Looks.Count, looks.Length);
        Assert.All(looks, item =>
        {
            var name = ((CataloguePiece)item.DataContext!).Name.Value;
            Assert.Equal((name, name), (Avalonia.Automation.AutomationProperties.GetName(item), ToolTip.GetTip(item)));
            Assert.True(App.Controls.PieceLayer.GetIsSketch(item.GetVisualDescendants().OfType<App.Controls.PieceLayer>().Single()));
        });
        Assert.False(App.Controls.PieceLayer.GetIsSketch(
            scene.Window.GetVisualDescendants().OfType<LayoutTransformControl>().First(zoom => zoom.Name == "Zoom")));
    }

    [AvaloniaFact]
    public void NoBackgroundIsOfferedForAWorkshopWidget()
    {
        using var scene = new Scene();
        var workshop = Start(scene);
        workshop.PanelIndex = (int)WorkshopPanel.Widget;
        Scene.Settle();
        Click(scene, Shown<CheckBox>(scene, box => Equals(box.Content, App.Theme.Texts.Current["widget.nobackground"])));
        Assert.True(workshop.Style.HasNoBackground);
        Assert.False(workshop.IsHardToRead);
        workshop.UndoCommand.Execute(null);
        Assert.False(workshop.Style.HasNoBackground);
    }

    [AvaloniaFact]
    public void ModifyingATemplateLeavesTheOriginalAlone()
    {
        using var scene = new Scene();
        var workshop = Start(scene);
        var original = workshop.Templates[0].Style;
        workshop.Edit(workshop.Design.Pieces[0] with { Text = "Moteur" });
        Assert.False(workshop.Style.LooksLike(original));
        workshop.LeaveCommand.Execute(null);
        Assert.True(scene.OpenWorkshop().Templates[0].Style.LooksLike(original));
    }

    [AvaloniaFact]
    public void APieceIsMovedWithOneUndoPerGesture()
    {
        using var scene = new Scene();
        var workshop = Start(scene);
        var before = workshop.Design;
        var first = before.Pieces[0];
        var start = OnScreen(scene, Board(scene), App.Controls.PieceLayout.AreaOf(first).Center);
        var below = new Vector(0, 60 * Board(scene).ZoomFactor);
        scene.Window.MouseDown(start, MouseButton.Left);
        scene.Window.MouseMove(start + (below / 2));
        scene.Window.MouseMove(start + below);
        scene.Window.MouseUp(start + below, MouseButton.Left);

        Assert.Equal(first.Id, workshop.SelectedId);
        Assert.Equal((int)WorkshopPanel.Piece, workshop.PanelIndex);
        Assert.True(workshop.Selected!.Row > workshop.Design.Pieces[1].Row);
        Assert.True(workshop.Design.IsValid);
        workshop.UndoCommand.Execute(null);
        Assert.True(before.LooksLike(workshop.Design));
        Assert.False(workshop.UndoCommand.CanExecute(null));
        workshop.RedoCommand.Execute(null);
        Assert.False(before.LooksLike(workshop.Design));
    }

    [AvaloniaFact]
    public void TheHandleStretchesThePieceAndNeverBreaksIt()
    {
        using var scene = new Scene();
        var workshop = Start(scene);
        workshop.Select(1);
        Scene.Settle();
        var piece = workshop.Selected!;
        var corner = OnScreen(scene, Board(scene), App.Controls.PieceLayout.AreaOf(piece).BottomRight) + new Vector(3, 3);
        scene.Window.MouseDown(corner, MouseButton.Left);
        scene.Window.MouseMove(corner + new Vector(4 * 16 * Board(scene).ZoomFactor, 0));
        Assert.Equal(piece.Columns + 4, workshop.Selected!.Columns);
        scene.Window.MouseMove(corner - new Vector(900, 900));
        scene.Window.MouseUp(corner - new Vector(900, 900), MouseButton.Left);
        Assert.Equal(Catalogue.ColumnsOf(piece).Minimum, workshop.Selected!.Columns);
        Assert.True(workshop.Design.IsValid);
    }

    [AvaloniaFact]
    public void APieceCanAlsoBeDraggedFromTheCatalogue()
    {
        using var scene = new Scene();
        var workshop = Start(scene);
        workshop.PanelIndex = (int)WorkshopPanel.Catalogue;
        Scene.Settle();
        var tile = Shown<Button>(scene, button => button.DataContext is CataloguePiece { Piece.Look: PieceLook.ThickBar });
        var from = tile.TranslatePoint(new Point(20, 20), scene.Window)!.Value;
        var to = OnScreen(scene, Board(scene), new Point(100, 2));
        scene.Window.MouseDown(from, MouseButton.Left);
        scene.Window.MouseMove(from + new Vector(20, 0));
        scene.Window.MouseMove(to);
        scene.Window.MouseUp(to, MouseButton.Left);
        Scene.Settle();

        Assert.Equal(3, workshop.Design.Pieces.Count);
        Assert.Equal(PieceLook.ThickBar, workshop.Selected!.Look);
        var area = App.Controls.PieceLayout.AreaOf(workshop.Selected).Inflate(16);
        Assert.True(area.Contains((to - OnScreen(scene, Board(scene), default)) / Board(scene).ZoomFactor), $"{area} is not under the mouse");
        Assert.True(workshop.Design.IsValid);
    }

    [AvaloniaFact]
    public void EverythingWorksWithTheKeyboard()
    {
        using var scene = new Scene();
        var workshop = Start(scene);
        workshop.Select(1);
        Board(scene).Focus();
        var before = workshop.Design;
        var piece = workshop.Selected!;

        Press(PhysicalKey.ArrowRight, RawInputModifiers.Shift);
        Assert.Equal(piece.Columns + 1, workshop.Selected!.Columns);
        Press(PhysicalKey.Z, RawInputModifiers.Control);
        Press(PhysicalKey.ArrowDown);
        Press(PhysicalKey.ArrowDown);
        Press(PhysicalKey.ArrowDown);
        Press(PhysicalKey.ArrowDown);
        Assert.True(workshop.Selected.Row > 0);
        Press(PhysicalKey.Z, RawInputModifiers.Control);
        Assert.True(before.LooksLike(workshop.Design));
        Press(PhysicalKey.Y, RawInputModifiers.Control);
        Assert.False(before.LooksLike(workshop.Design));

        var count = workshop.Design.Pieces.Count;
        Press(PhysicalKey.D, RawInputModifiers.Control);
        Assert.Equal(count + 1, workshop.Design.Pieces.Count);
        Press(PhysicalKey.Delete);
        Assert.Equal(count, workshop.Design.Pieces.Count);
        Assert.False(workshop.HasSelection);

        void Press(PhysicalKey key, RawInputModifiers modifiers = RawInputModifiers.None)
        {
            scene.Window.KeyPressQwerty(key, modifiers);
            scene.Window.KeyReleaseQwerty(key, modifiers);
            Scene.Settle();
        }
    }

    [AvaloniaFact]
    public void AStyleOrAValueChangesWithoutLosingThePiece()
    {
        using var scene = new Scene();
        var workshop = Start(scene);
        workshop.Select(2);
        workshop.Piece.Text = "Ma RAM";
        workshop.Piece.Look = workshop.Piece.Looks.Single(look => look.Piece.Look == PieceLook.FilledCurve);
        Assert.Equal((2, "Ma RAM", PieceLook.FilledCurve), (workshop.SelectedId, workshop.Selected!.Text, workshop.Selected.Look));
        workshop.Piece.Value = PieceViewModel.Values.Single(choice => choice.Value == PieceValue.Network);
        Assert.Equal((2, "", PieceLook.Speeds), (workshop.SelectedId, workshop.Selected.Text, workshop.Selected.Look));
        Assert.Equal(Catalogue.LooksOf(PieceValue.Network), workshop.Piece.Looks.Select(look => look.Piece.Look));
        Assert.True(workshop.Design.IsValid);
    }

    [AvaloniaFact]
    public void TheSameColorsReachEveryPieceAndTidyingKeepsThemAll()
    {
        using var scene = new Scene();
        var workshop = Start(scene);
        workshop.Add(Catalogue.Create(PieceValue.Clock, PieceLook.Dial));
        workshop.Piece.Drawing.Color = "#8C6CBA";
        workshop.UseSameColorsCommand.Execute(null);
        Assert.All(workshop.Design.Pieces, piece => Assert.Equal("#8C6CBA", piece.Drawing));
        workshop.TidyCommand.Execute(null);
        Assert.Equal(3, workshop.Design.Pieces.Count);
        Assert.True(workshop.Design.IsValid);
        workshop.Select(null);
        workshop.UseSameColorsCommand.Execute(null);
        Assert.All(workshop.Design.Pieces, piece => Assert.Null(piece.Drawing));
    }

    [AvaloniaFact]
    public void TheFourStatesAreShownAtOnceAndOnlyChangeTheWidget()
    {
        using var scene = new Scene();
        var workshop = Start(scene);
        var thresholds = scene.Shell.Preferences.Thresholds;
        var states = workshop.States;
        states.IsOpen = true;
        foreach (var level in Enum.GetValues<AlertLevel>())
        {
            states.LevelIndex = (int)level;
            Assert.Equal(level, workshop.Preview.Reading!.Of(Measure.Memory).Level);
        }

        states.HasOwnLimits = true;
        states.Rows[1].Limit = 30;
        states.Percent = 31;
        Assert.Equal(AlertLevel.Watch, workshop.Preview.Reading!.Of(Measure.Memory).Level);
        states.Percent = 29;
        Assert.Equal(AlertLevel.Calm, workshop.Preview.Reading!.Of(Measure.Memory).Level);
        Assert.Same(thresholds, scene.Shell.Preferences.Thresholds);

        Assert.Empty(states.Warning);
        states.Rows[2].Color.Color = states.Rows[3].Color.Color = "#CB4F4A";
        Assert.Equal("Orange and Red look too much alike.", states.Warning);
        states.Rows[2].Color.Color = "#181818";
        Assert.Contains("hard to see", states.Warning, StringComparison.Ordinal);
        states.ResetCommand.Execute(null);
        Assert.Empty(states.Warning);
        Assert.Equal(WidgetStates.Usual, workshop.Design.States);
        states.IsOpen = false;
        Assert.Equal(AlertLevel.Calm, workshop.Preview.Reading!.Of(Measure.Memory).Level);
    }

    [AvaloniaFact]
    public void TheWorkInProgressSurvivesAndIsReplacedOnlyAfterAYes()
    {
        using var scene = new Scene();
        var workshop = Start(scene);
        Assert.Null(scene.Shell.Preferences.WorkInProgress);
        workshop.Add(Catalogue.Create(PieceValue.Decoration, PieceLook.Icon));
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
        Assert.Equal(8, workshop.Templates.Count);
        Assert.All(workshop.Templates, template => Assert.True(template.Style.Design!.IsValid));
        Assert.All(workshop.Templates, template => Assert.True(App.Theme.WidgetColors.AreReadable(template.Style)));
        workshop.Edit(workshop.Design.Find(2)! with { Letters = App.Theme.WidgetColors.Named("Widget.Black") });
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
        while (workshop.Add(Catalogue.Create(PieceValue.Decoration, PieceLook.Icon)))
        {
        }

        Assert.Equal(WidgetDesign.MaximumPieces, workshop.Design.Pieces.Count);
        Assert.Contains("30", workshop.Message, StringComparison.Ordinal);
        workshop.DuplicateCommand.Execute(null);
        Assert.Equal(WidgetDesign.MaximumPieces, workshop.Design.Pieces.Count);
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
    public void PartsAreReadAgainEachTimeTheScreenOpens()
    {
        using var scene = new Scene();
        scene.Hardware.Broken.Add(PartKind.Screens);
        scene.GoTo(scene.Shell.Components);
        var rows = scene.Shell.Components.Rows;
        Assert.Equal("Not available", rows[(int)PartKind.Screens].Sentence);
        Assert.False(rows[(int)PartKind.Drives].HasProblem);

        scene.GoTo(scene.Shell.Home);
        scene.Hardware.Broken.Clear();
        scene.Hardware.Broken.Add(PartKind.Board);
        scene.Hardware.Pc = ExamplePc.OldTower with { Parts = [.. ExamplePc.OldTower.Parts, new ScreensPart([new PcScreen { Width = 800, Height = 600 }])] };
        scene.GoTo(scene.Shell.Components);
        Assert.Contains("800", rows[(int)PartKind.Screens].Sentence, StringComparison.Ordinal);
        Assert.True(rows[(int)PartKind.Drives].HasProblem);
        Assert.Equal("Not available", rows[(int)PartKind.Board].Sentence);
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

    private static void Click(Scene scene, Control control)
    {
        var center = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), scene.Window)!.Value;
        scene.Window.MouseDown(center, MouseButton.Left);
        scene.Window.MouseUp(center, MouseButton.Left);
        Scene.Settle();
    }

    private static T Shown<T>(Scene scene, Func<T, bool> isWanted)
        where T : Control =>
        scene.Window.GetVisualDescendants().OfType<T>().Single(control => control.IsEffectivelyVisible && isWanted(control));

    private static WorkshopViewModel Start(Scene scene)
    {
        var workshop = scene.OpenWorkshop();
        workshop.ChooseCommand.Execute(workshop.Templates[0]);
        Scene.Settle();
        return workshop;
    }

    private static WorkshopBoard Board(Scene scene) => scene.Window.GetVisualDescendants().OfType<WorkshopBoard>().Single();

    private static Point OnScreen(Scene scene, WorkshopBoard board, Point design) =>
        board.TranslatePoint(board.Origin + (design * board.ZoomFactor), scene.Window)!.Value;
}
