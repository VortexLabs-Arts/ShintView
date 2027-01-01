using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using ShintView.App.ViewModels;
using ShintView.App.Views;
using ShintView.Core.Alerts;
using ShintView.Core.Widgets;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Screens;

public sealed class PlacingTests
{
    private static readonly DeskScreen Main = new(new(0, 0, 1920, 1080), new(0, 0, 1920, 1040), 1);
    private static readonly DeskScreen Large = new(new(1920, 0, 3840, 2160), new(1920, 0, 3840, 2100), 2);

    private readonly List<WidgetPlace?> _ends = [];

    [AvaloniaFact]
    public void TheWidgetFollowsTheMouseThenIsSaved()
    {
        using var desk = new FrozenDesk(_ends, Main);
        var start = desk.Placing.Place;
        Assert.Equal((WidgetCorner.TopRight, 16), (start.Corner, start.Y));
        desk.Drag(new Point(start.X + 20, 30), new Point(start.X - 480, 330));
        Assert.Equal((WidgetCorner.Free, start.X - 500, start.Y + 300), (desk.Placing.Place.Corner, desk.Placing.Place.X, desk.Placing.Place.Y));
        Assert.Empty(_ends);
        desk.Press("Save");
        Assert.Equal(desk.Placing.Place, Assert.Single(_ends));
    }

    [AvaloniaFact]
    public void CloseToACornerTheWidgetIsAlignedUnlessItIsTurnedOff()
    {
        using var desk = new FrozenDesk(_ends, Main);
        var start = desk.Placing.Place;
        desk.Drag(new Point(start.X + 20, 30), new Point(50, 34));
        Assert.Equal((WidgetCorner.TopLeft, 16, 16), (desk.Placing.Place.Corner, desk.Placing.Place.X, desk.Placing.Place.Y));
        desk.Placing.AlignsToCorners = false;
        Assert.Equal((WidgetCorner.Free, 30, 20), (desk.Placing.Place.Corner, desk.Placing.Place.X, desk.Placing.Place.Y));
        desk.Press("Save");
        Assert.False(Assert.Single(_ends)!.AlignsToCorners);
    }

    [AvaloniaFact]
    public void EscapeAndCancelChangeNothing()
    {
        using var desk = new FrozenDesk(_ends, Main);
        desk.Window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        desk.Press("Cancel");
        Assert.Equal([null, null], _ends);
    }

    [AvaloniaFact]
    public void TheKeyboardIsEnough()
    {
        using var desk = new FrozenDesk(_ends, Main);
        var start = desk.Placing.Place;
        desk.Window.KeyPressQwerty(PhysicalKey.ArrowLeft, RawInputModifiers.None);
        Assert.Equal((WidgetCorner.Free, start.X - 16), (desk.Placing.Place.Corner, desk.Placing.Place.X));
        desk.Window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.Control);
        Assert.Equal(start.Y + 1, desk.Placing.Place.Y);
        desk.Window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Assert.Equal(desk.Placing.Place, Assert.Single(_ends));
    }

    [AvaloniaFact]
    public void TheWidgetCrossesToAnEnlargedScreen()
    {
        using var desk = new FrozenDesk(_ends, Main, Large);
        var start = desk.Placing.Place;
        desk.Drag(new Point(start.X + 20, 30), new Point(1920 + 1020, 530));
        var place = desk.Placing.Place;
        Assert.Equal((2920, 516), (place.X, place.Y));
        Assert.Equal((2920d, 516d), desk.DrawnAt(0));
        Assert.Equal((500d, 258d), desk.DrawnAt(1));
    }

    private sealed class FrozenDesk : IDisposable
    {
        private readonly PlacingView[] _views;
        private readonly Window[] _windows;

        public FrozenDesk(List<WidgetPlace?> ends, params DeskScreen[] screens)
        {
            App.Theme.Texts.Current.Use("en");
            var widget = new WidgetViewModel(WidgetStyle.Default, MeasureThresholds.Defaults);
            WidgetExample.Calm.ShowIn(widget);
            Placing = new PlacingViewModel(widget, WidgetPlace.Default, screens, ends.Add);
            _views = [.. screens.Select(screen => new PlacingView { Screen = screen, DataContext = Placing })];
            _windows = [.. _views.Zip(screens, (view, screen) => new Window
            {
                Content = view, Width = screen.All.Width / screen.Scale, Height = screen.All.Height / screen.Scale,
            })];
            foreach (var window in _windows.Reverse())
            {
                window.Show();
            }

            _views[0].TakeFocus();
            Scene.Settle();
        }

        public PlacingViewModel Placing { get; }

        public Window Window => _windows[0];

        public (double Left, double Top) DrawnAt(int screen)
        {
            var held = _views[screen].GetVisualDescendants().OfType<ContentControl>().Single(control => control.Name == "Held");
            return (Canvas.GetLeft(held), Canvas.GetTop(held));
        }

        public void Drag(Point from, Point to)
        {
            Window.MouseDown(from, MouseButton.Left);
            Window.MouseMove(from + ((to - from) / 2));
            Window.MouseMove(to);
            Window.MouseUp(to, MouseButton.Left);
            Scene.Settle();
        }

        public void Press(string name)
        {
            var button = _views[0].GetVisualDescendants().OfType<Button>().Single(button => button.Content as string == name);
            var center = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), Window)!.Value;
            Window.MouseDown(center, MouseButton.Left);
            Window.MouseUp(center, MouseButton.Left);
            Scene.Settle();
        }

        public void Dispose()
        {
            foreach (var window in _windows)
            {
                window.Close();
            }
        }
    }
}
