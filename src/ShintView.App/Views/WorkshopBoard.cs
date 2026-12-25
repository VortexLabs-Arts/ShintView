using System.ComponentModel;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using ShintView.App.ViewModels;
using ShintView.Core.Widgets;

namespace ShintView.App.Views;

public sealed class WorkshopBoard : Control
{
    private const double Space = 40;
    private const double LargestZoom = 2.5;
    private const double Touch = 28;
    private const double Reach = 6;
    private const double HandleSize = 12;
    private const double FrameGap = 3;
    private const double StartDistance = 3;

    private WorkshopViewModel? _workshop;
    private Vector _grab;
    private Point _pressedAt;
    private bool _isDragging;
    private bool _hasMoved;
    private (bool FromLeft, bool FromTop)? _corner;

    static WorkshopBoard() => FocusableProperty.OverrideDefaultValue<WorkshopBoard>(true);

    public event Action<double>? ZoomChanged;

    public double ZoomFactor { get; private set; } = 1;

    private Point Origin => new(
        (Bounds.Width - (_workshop!.Design.Width * ZoomFactor)) / 2, (Bounds.Height - (_workshop.Design.Height * ZoomFactor)) / 2);

    public bool TakeNew(BlockKind kind, PointerEventArgs e)
    {
        var position = e.GetPosition(this);
        if (_workshop is not { } workshop || !new Rect(Bounds.Size).Contains(position))
        {
            return false;
        }

        var at = ToDesign(position);
        if (workshop.Add(kind, at.X, at.Y) is null || workshop.Selected is not { } block)
        {
            return true;
        }

        _grab = new Vector(block.Area.Width / 2, block.Area.Height / 2);
        _corner = null;
        (_isDragging, _hasMoved) = (true, true);
        e.Pointer.Capture(this);
        Focus();
        return true;
    }

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        if (_workshop is not { IsEditing: true } workshop)
        {
            return;
        }

        var frame = new Rect(Origin, new Size(workshop.Design.Width, workshop.Design.Height) * ZoomFactor);
        if (workshop.ShowsGrid)
        {
            DrawGrid(context, frame);
        }

        var accent = Find("Accent");
        foreach (var guide in workshop.Guides)
        {
            var (start, end) = guide.IsVertical
                ? (new Point(frame.X + (guide.At * ZoomFactor), frame.Y - Space), new Point(frame.X + (guide.At * ZoomFactor), frame.Bottom + Space))
                : (new Point(frame.X - Space, frame.Y + (guide.At * ZoomFactor)), new Point(frame.Right + Space, frame.Y + (guide.At * ZoomFactor)));
            context.DrawLine(new Pen(accent, 1), start, end);
        }

        if (workshop.Selected is { } block)
        {
            var area = ToScreen(block.Area).Inflate(FrameGap);
            context.DrawRectangle(null, new Pen(Find("Card"), 3), area, 4, 4);
            context.DrawRectangle(null, new Pen(accent, 1.5), area, 4, 4);
            foreach (var corner in Corners(area))
            {
                context.DrawEllipse(Find("Card"), new Pen(accent, 2), corner.At, HandleSize / 2, HandleSize / 2);
            }
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new ControlAutomationPeer(this);

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        _workshop?.PropertyChanged -= OnWorkshopChanged;
        _workshop = DataContext as WorkshopViewModel;
        _workshop?.PropertyChanged += OnWorkshopChanged;
        FitZoom();
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        FitZoom();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (_workshop is not { IsEditing: true } workshop || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        Focus();
        _pressedAt = e.GetPosition(this);
        _hasMoved = false;
        var at = ToDesign(_pressedAt);
        _corner = CornerAt(_pressedAt);
        if (_corner is { } corner && workshop.Selected is { } stretched)
        {
            var area = stretched.Area;
            _grab = at - new Point(corner.FromLeft ? area.X : area.Right, corner.FromTop ? area.Y : area.Bottom);
        }
        else if (workshop.Design.At(at.X, at.Y, Touch / ZoomFactor) is { } block)
        {
            workshop.Select(block.Id);
            _grab = at - new Point(block.Area.X, block.Area.Y);
        }
        else
        {
            workshop.Select(null);
            return;
        }

        _isDragging = true;
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_workshop is not { } workshop)
        {
            return;
        }

        var position = e.GetPosition(this);
        if (!_isDragging)
        {
            Cursor = new Cursor(CursorAt(position));
            return;
        }

        _hasMoved |= Point.Distance(position, _pressedAt) > StartDistance;
        if (!_hasMoved)
        {
            return;
        }

        var target = ToDesign(position) - _grab;
        if (_corner is { } corner)
        {
            workshop.StretchTo(corner.FromLeft, corner.FromTop, target.X, target.Y, Reach / ZoomFactor);
        }
        else
        {
            workshop.MoveTo(target.X, target.Y, Reach / ZoomFactor);
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        e.Pointer.Capture(null);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _isDragging = false;
        _corner = null;
        _workshop?.EndGesture();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_workshop is not { } workshop || e.Handled || e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            return;
        }

        var resizes = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        switch (e.Key)
        {
            case Key.Left when workshop.HasSelection:
                workshop.Nudge(-1, 0, resizes);
                break;
            case Key.Right when workshop.HasSelection:
                workshop.Nudge(1, 0, resizes);
                break;
            case Key.Up when workshop.HasSelection:
                workshop.Nudge(0, -1, resizes);
                break;
            case Key.Down when workshop.HasSelection:
                workshop.Nudge(0, 1, resizes);
                break;
            case Key.Delete or Key.Back when workshop.HasSelection:
                workshop.DeleteCommand.Execute(null);
                break;
            case Key.Escape when workshop.HasSelection:
                workshop.Select(null);
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private void OnWorkshopChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(WorkshopViewModel.Design) or nameof(WorkshopViewModel.IsEditing))
        {
            FitZoom();
        }

        InvalidateVisual();
    }

    private void FitZoom()
    {
        if (_workshop is not { } workshop || Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return;
        }

        const double step = 4;
        var zoom = Math.Min((Bounds.Width - Space) / workshop.Design.Width, (Bounds.Height - Space) / workshop.Design.Height);
        ZoomFactor = Math.Clamp(Math.Floor(zoom * step) / step, 1 / step, LargestZoom);
        ZoomChanged?.Invoke(ZoomFactor);
        InvalidateVisual();
    }

    private void DrawGrid(DrawingContext context, Rect frame)
    {
        const double step = 2 * DesignEditing.GridStep;
        var dots = new StreamGeometry();
        using (var pencil = dots.Open())
        {
            for (var y = frame.Y + (step * ZoomFactor); y < frame.Bottom - 1; y += step * ZoomFactor)
            {
                for (var x = frame.X + (step * ZoomFactor); x < frame.Right - 1; x += step * ZoomFactor)
                {
                    pencil.BeginFigure(new Point(x - 0.5, y - 0.5), isFilled: true);
                    pencil.LineTo(new Point(x + 0.5, y - 0.5));
                    pencil.LineTo(new Point(x + 0.5, y + 0.5));
                    pencil.LineTo(new Point(x - 0.5, y + 0.5));
                    pencil.EndFigure(isClosed: true);
                }
            }
        }

        using (context.PushOpacity(0.5))
        {
            context.DrawGeometry(Find("FieldLine"), null, dots);
        }
    }

    private StandardCursorType CursorAt(Point position) => CornerAt(position) switch
    {
        (true, true) or (false, false) => StandardCursorType.TopLeftCorner,
        not null => StandardCursorType.TopRightCorner,
        _ => ToDesign(position) is var at && _workshop!.Design.At(at.X, at.Y, Touch / ZoomFactor) is not null
            ? StandardCursorType.SizeAll
            : StandardCursorType.Arrow,
    };

    private (bool FromLeft, bool FromTop)? CornerAt(Point position)
    {
        if (_workshop?.Selected is not { } block)
        {
            return null;
        }

        var nearest = Corners(ToScreen(block.Area).Inflate(FrameGap)).MinBy(corner => Point.Distance(corner.At, position));
        return Point.Distance(nearest.At, position) <= Touch / 2 ? (nearest.FromLeft, nearest.FromTop) : null;
    }

    private static (Point At, bool FromLeft, bool FromTop)[] Corners(Rect area) =>
    [
        (area.TopLeft, true, true),
        (area.TopRight, false, true),
        (area.BottomLeft, true, false),
        (area.BottomRight, false, false),
    ];

    private Point ToDesign(Point position) => (position - Origin) / ZoomFactor is var vector ? new Point(vector.X, vector.Y) : default;

    private Rect ToScreen(BlockArea area) => new(
        Origin.X + (area.X * ZoomFactor), Origin.Y + (area.Y * ZoomFactor), area.Width * ZoomFactor, area.Height * ZoomFactor);

    private IBrush? Find(string key) => this.TryFindResource(key, ActualThemeVariant, out var value) ? value as IBrush : null;
}
