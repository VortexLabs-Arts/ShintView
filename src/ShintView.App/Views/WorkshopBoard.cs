using System.ComponentModel;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using ShintView.App.Controls;
using ShintView.App.ViewModels;
using ShintView.Core.Widgets;

namespace ShintView.App.Views;

public sealed class WorkshopBoard : Control
{
    private const double Space = 48;
    private const double LargestZoom = 2;
    private const double Touch = 32;
    private const double HandleSize = 14;
    private const double StartDistance = 4;

    private WorkshopViewModel? _workshop;
    private WidgetDesign? _start;
    private WidgetPiece? _held;
    private Point _startOrigin;
    private Vector _grab;
    private Point _pressedAt;
    private bool _hasMoved;
    private bool _isStretching;

    static WorkshopBoard() => FocusableProperty.OverrideDefaultValue<WorkshopBoard>(true);

    public event Action? FrameChanged;

    public double ZoomFactor { get; private set; } = 1;

    public Point Origin { get; private set; }

    public bool TakeNew(WidgetPiece piece, PointerEventArgs e)
    {
        if (_workshop is not { } workshop || !new Rect(Bounds.Size).Contains(e.GetPosition(this)))
        {
            return false;
        }

        if (workshop.Add(piece) && workshop.Selected is { } added)
        {
            var area = PieceLayout.AreaOf(added);
            Hold(added, new Vector(area.Width / 2, area.Height / 2), isStretching: false, e);
            _hasMoved = true;
            DragTo(e.GetPosition(this));
        }

        return true;
    }

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        if (_workshop is not { IsEditing: true, HasPieces: true } workshop)
        {
            return;
        }

        if (_held is not null)
        {
            DrawGrid(context, workshop.Design);
        }

        if (workshop.Selected is not { } piece)
        {
            return;
        }

        var accent = Find("Accent");
        var area = Frame(piece);
        context.DrawRectangle(null, new Pen(Find("Card"), 3), area, 6, 6);
        context.DrawRectangle(null, new Pen(accent, 1.5), area, 6, 6);
        context.DrawEllipse(Find("Card"), new Pen(accent, 2), area.BottomRight, HandleSize / 2, HandleSize / 2);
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
        var at = ToDesign(_pressedAt);
        if (IsOnHandle(_pressedAt) && workshop.Selected is { } stretched)
        {
            Hold(stretched, at - PieceLayout.AreaOf(stretched).BottomRight, isStretching: true, e);
        }
        else if (PieceAt(at) is { } piece)
        {
            workshop.Select(piece.Id);
            workshop.PanelIndex = (int)WorkshopPanel.Piece;
            Hold(piece, at - PieceLayout.AreaOf(piece).TopLeft, isStretching: false, e);
        }
        else
        {
            workshop.Select(null);
        }

        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var position = e.GetPosition(this);
        if (_held is null)
        {
            Cursor = new Cursor(
                IsOnHandle(position) ? StandardCursorType.BottomRightCorner
                : _workshop is not null && PieceAt(ToDesign(position)) is not null ? StandardCursorType.SizeAll
                : StandardCursorType.Arrow);
            return;
        }

        DragTo(position);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        e.Pointer.Capture(null);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _held = null;
        _start = null;
        _workshop?.EndGesture();
        FitZoom();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_workshop is not { HasSelection: true } workshop || e.Handled || e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            return;
        }

        var resizes = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        switch (e.Key)
        {
            case Key.Left:
                workshop.Nudge(-1, 0, resizes);
                break;
            case Key.Right:
                workshop.Nudge(1, 0, resizes);
                break;
            case Key.Up:
                workshop.Nudge(0, -1, resizes);
                break;
            case Key.Down:
                workshop.Nudge(0, 1, resizes);
                break;
            case Key.Delete or Key.Back:
                workshop.DeleteCommand.Execute(null);
                break;
            case Key.Escape:
                workshop.Select(null);
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private void DragTo(Point position)
    {
        if (_workshop is not { } workshop || _held is not { } held || _start is not { } start)
        {
            return;
        }

        _hasMoved |= Point.Distance(position, _pressedAt) > StartDistance;
        if (!_hasMoved)
        {
            return;
        }

        var target = ((position - _startOrigin) / ZoomFactor) - _grab;
        if (_isStretching)
        {
            var area = PieceLayout.AreaOf(held);
            workshop.Stretch(
                start,
                held,
                (int)Math.Round((target.X - area.X + Catalogue.Gap) / Catalogue.CellWidth),
                (int)Math.Round((target.Y - area.Y + Catalogue.Gap) / Catalogue.CellHeight));
        }
        else if (workshop.Drag(
            start,
            held,
            (int)Math.Round((target.X - WidgetDesign.Edge - (Catalogue.Gap / 2)) / Catalogue.CellWidth),
            (int)Math.Round((target.Y - WidgetDesign.Edge - (Catalogue.Gap / 2)) / Catalogue.CellHeight)) is { } placement)
        {
            Origin = _startOrigin
                - (new Vector(placement.ShiftRight * Catalogue.CellWidth, placement.ShiftDown * Catalogue.CellHeight) * ZoomFactor);
            FrameChanged?.Invoke();
        }
    }

    private void Hold(WidgetPiece piece, Vector grab, bool isStretching, PointerEventArgs e)
    {
        _start = _workshop!.Design;
        _held = piece;
        _startOrigin = Origin;
        _grab = grab;
        _isStretching = isStretching;
        _hasMoved = false;
        e.Pointer.Capture(this);
        InvalidateVisual();
    }

    private void OnWorkshopChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(WorkshopViewModel.Design) or nameof(WorkshopViewModel.IsEditing) && _held is null)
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
        var design = workshop.Design;
        var zoom = Math.Min((Bounds.Width - Space) / design.Width, (Bounds.Height - Space) / design.Height);
        ZoomFactor = Math.Clamp(Math.Floor(zoom * step) / step, 1 / step, LargestZoom);
        Origin = new Point((Bounds.Width - (design.Width * ZoomFactor)) / 2, (Bounds.Height - (design.Height * ZoomFactor)) / 2);
        FrameChanged?.Invoke();
        InvalidateVisual();
    }

    private void DrawGrid(DrawingContext context, WidgetDesign design)
    {
        var brush = Find("FieldLine");
        using (context.PushOpacity(0.6))
        {
            for (var row = 0; row <= design.Rows; row += 2)
            {
                for (var column = 0; column <= design.Columns; column++)
                {
                    var dot = Origin + (new Vector(
                        WidgetDesign.Edge + (column * Catalogue.CellWidth), WidgetDesign.Edge + (row * Catalogue.CellHeight)) * ZoomFactor);
                    context.DrawEllipse(brush, null, dot, 1, 1);
                }
            }
        }
    }

    private WidgetPiece? PieceAt(Point at) => _workshop!.Design.Pieces.FirstOrDefault(piece =>
        PieceLayout.AreaOf(piece).Inflate(Math.Max(Catalogue.Gap / 2, (Touch / ZoomFactor / 2) - (piece.Rows * Catalogue.CellHeight / 2))).Contains(at));

    private bool IsOnHandle(Point position) =>
        _workshop?.Selected is { } piece && Point.Distance(Frame(piece).BottomRight, position) <= Touch / 2;

    private Rect Frame(WidgetPiece piece)
    {
        const double around = 3;
        var area = PieceLayout.AreaOf(piece);
        return new Rect(Origin + (new Vector(area.X, area.Y) * ZoomFactor), area.Size * ZoomFactor).Inflate(around);
    }

    private Point ToDesign(Point position) => new Point(0, 0) + ((position - Origin) / ZoomFactor);

    private IBrush? Find(string key) => this.TryFindResource(key, ActualThemeVariant, out var value) ? value as IBrush : null;
}
