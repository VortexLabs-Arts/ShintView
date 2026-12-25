using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

namespace ShintView.App.Views;

public sealed partial class WidgetWindow : Window
{
    private const int DragStart = 4;

    private PixelPoint? _pressed;
    private PixelPoint _origin;
    private bool _isDragging;

    public WidgetWindow()
    {
        InitializeComponent();
        Handle.PointerPressed += OnPressed;
        Handle.PointerMoved += OnMoved;
        Handle.PointerReleased += OnReleased;
        Handle.PointerCaptureLost += (_, _) => (_pressed, _isDragging) = (null, false);
    }

    public event Action? Clicked;

    public event Action<PixelPoint>? Dragged;

    public bool IsDragging => _isDragging;

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            _pressed = this.PointToScreen(e.GetPosition(this));
            _origin = Position;
            e.Pointer.Capture(Handle);
        }
    }

    private void OnMoved(object? sender, PointerEventArgs e)
    {
        if (_pressed is not { } start)
        {
            return;
        }

        var shift = this.PointToScreen(e.GetPosition(this)) - start;
        _isDragging |= Math.Abs(shift.X) >= DragStart || Math.Abs(shift.Y) >= DragStart;
        if (_isDragging)
        {
            Position = _origin + shift;
        }
    }

    private void OnReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_pressed is null)
        {
            return;
        }

        var wasDragging = _isDragging;
        e.Pointer.Capture(null);
        (_pressed, _isDragging) = (null, false);
        if (wasDragging)
        {
            Dragged?.Invoke(Position);
        }
        else
        {
            Clicked?.Invoke();
        }
    }
}
