using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using ShintView.App.ViewModels;
using ShintView.Core.Widgets;

namespace ShintView.App.Views;

public sealed partial class PlacingView : UserControl
{
    private const int Step = 16;
    private const int SmallStep = 1;

    private PlacingViewModel? _placing;
    private PixelPoint? _grip;

    public PlacingView()
    {
        InitializeComponent();
        Held.SizeChanged += (_, e) => _placing?.Measure(e.NewSize.Width, e.NewSize.Height);
        Held.PointerPressed += OnPressed;
        Held.PointerMoved += OnMoved;
        Held.PointerReleased += (_, e) => e.Pointer.Capture(null);
        Held.PointerCaptureLost += (_, _) => _grip = null;
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
    }

    public DeskScreen? Screen { get; init; }

    public Bitmap? Frozen { init => Picture.Source = value; }

    public void TakeFocus() => Held.Focus();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        _placing?.PropertyChanged -= OnPlacingChanged;
        _placing = DataContext as PlacingViewModel;
        _placing?.PropertyChanged += OnPlacingChanged;
    }

    private void OnPlacingChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_placing is { Place: var place } && Screen is { } screen)
        {
            Canvas.SetLeft(Held, (place.X - screen.All.X) / screen.Scale);
            Canvas.SetTop(Held, (place.Y - screen.All.Y) / screen.Scale);
        }
    }

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_placing is { } placing && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            _grip = this.PointToScreen(e.GetPosition(this)) - new PixelPoint(placing.Place.X, placing.Place.Y);
            e.Pointer.Capture(Held);
            Held.Focus();
            e.Handled = true;
        }
    }

    private void OnMoved(object? sender, PointerEventArgs e)
    {
        if (_grip is { } grip)
        {
            var place = this.PointToScreen(e.GetPosition(this)) - grip;
            _placing?.MoveTo(place.X, place.Y);
        }
    }

    private void OnKey(object? sender, KeyEventArgs e)
    {
        if (_placing is not { } placing)
        {
            return;
        }

        var step = e.KeyModifiers.HasFlag(KeyModifiers.Control) ? SmallStep : Step;
        var (x, y) = e.Key switch
        {
            Key.Left => (-step, 0),
            Key.Right => (step, 0),
            Key.Up => (0, -step),
            Key.Down => (0, step),
            _ => (0, 0),
        };
        if (e.Key == Key.Escape)
        {
            placing.CancelCommand.Execute(null);
        }
        else if ((x, y) != (0, 0))
        {
            placing.MoveBy(x, y);
        }
        else if (e.Key != Key.Enter || !Held.IsFocused)
        {
            return;
        }
        else
        {
            placing.SaveCommand.Execute(null);
        }

        e.Handled = true;
    }
}
