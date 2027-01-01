using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.Core.Widgets;

namespace ShintView.App.ViewModels;

/// <summary>The widget while it is held over the frozen screens.</summary>
public sealed partial class PlacingViewModel : ObservableObject
{
    private readonly WidgetPlace _start;
    private readonly Action<WidgetPlace?> _end;
    private (int X, int Y)? _held;
    private double _width;
    private double _height;

    /// <param name="screens">The main screen first.</param>
    /// <param name="end">Receives the chosen place, or nothing when the widget stays where it was.</param>
    public PlacingViewModel(WidgetViewModel widget, WidgetPlace start, IReadOnlyList<DeskScreen> screens, Action<WidgetPlace?> end)
    {
        (Widget, Screens, _start, _end) = (widget, screens, start, end);
        Place = start;
        AlignsToCorners = start.AlignsToCorners;
    }

    public WidgetViewModel Widget { get; }

    public IReadOnlyList<DeskScreen> Screens { get; }

    [ObservableProperty]
    public partial WidgetPlace Place { get; private set; }

    [ObservableProperty]
    public partial bool AlignsToCorners { get; set; }

    public void Measure(double width, double height)
    {
        (_width, _height) = (width, height);
        Refresh();
    }

    public void MoveTo(int x, int y)
    {
        _held = (x, y);
        Refresh();
    }

    public void MoveBy(int x, int y)
    {
        var (from, to) = (Place, (X: Place.X + x, Y: Place.Y + y));
        MoveTo(to.X, to.Y);

        // Close to a corner, the alignment would bring the widget back at each press.
        if (((Place.X - from.X) * x) + ((Place.Y - from.Y) * y) <= 0)
        {
            Place = Settle(to.X, to.Y, aligns: false);
        }
    }

    partial void OnAlignsToCornersChanged(bool value)
    {
        if (_height > 0)
        {
            _held ??= (Place.X, Place.Y);
            Refresh();
        }
    }

    private void Refresh() => Place = _held is { } held ? Settle(held.X, held.Y, AlignsToCorners) : WhereItIs();

    private WidgetPlace WhereItIs()
    {
        if (_start.Corner == WidgetCorner.Free)
        {
            return Settle(_start.X, _start.Y, aligns: false);
        }

        var main = Screens[0];
        var (x, y) = WidgetPlacement.Locate(
            _start, (int)(_width * main.Scale), (int)(_height * main.Scale), (int)(WidgetPlacement.Margin * main.Scale), main.Free, []);
        return _start with { X = x, Y = y };
    }

    private WidgetPlace Settle(int x, int y, bool aligns) =>
        WidgetPlacement.Settle(_start with { AlignsToCorners = aligns }, x, y, _width, _height, Screens) with { AlignsToCorners = AlignsToCorners };

    [RelayCommand]
    private void Save() => _end(Place);

    [RelayCommand]
    private void Cancel() => _end(null);
}
