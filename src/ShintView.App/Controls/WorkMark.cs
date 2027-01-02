using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using Avalonia.Skia;
using SkiaSharp;

namespace ShintView.App.Controls;

/// <summary>A light that moves while ShintView works. It is drawn apart from the screen, so a busy screen does not slow it down.</summary>
public abstract class WorkMark : Control
{
    public static readonly StyledProperty<IBrush?> FillProperty =
        AvaloniaProperty.Register<WorkMark, IBrush?>(nameof(Fill));

    public static readonly StyledProperty<bool> MovesProperty =
        AvaloniaProperty.Register<WorkMark, bool>(nameof(Moves));

    private CompositionCustomVisual? _visual;
    private Presence? _presence;

    static WorkMark() => IsHitTestVisibleProperty.OverrideDefaultValue<WorkMark>(false);

    protected WorkMark(double size)
    {
        Width = size;
        Height = size;
    }

    public IBrush? Fill
    {
        get => GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    public bool Moves
    {
        get => GetValue(MovesProperty);
        set => SetValue(MovesProperty, value);
    }

    public bool IsMoving => Moves && _presence is { IsShown: true, IsMinimized: false };

    /// <summary>The moment of the movement shown when Windows asks for fewer animations.</summary>
    protected abstract double StillTime { get; }

    /// <summary>Gives the drawing of one moment. It is called away from the screen, and must not read this control.</summary>
    protected abstract Action<SKCanvas, double> Drawing(SKColor color);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (ElementComposition.GetElementVisual(this)?.Compositor is { } compositor)
        {
            _visual = compositor.CreateCustomVisual(new Painter());
            ElementComposition.SetElementChildVisual(this, _visual);
        }

        _presence = new Presence(this, Refresh);
        Refresh();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _presence?.Forget();
        _presence = null;
        _visual?.SendHandlerMessage(Look.Hidden);
        ElementComposition.SetElementChildVisual(this, null);
        _visual = null;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == FillProperty || change.Property == MovesProperty || change.Property == BoundsProperty)
        {
            Refresh();
        }
    }

    protected void Refresh()
    {
        if (_visual is not { } visual)
        {
            return;
        }

        visual.Size = new Vector(Bounds.Width, Bounds.Height);
        visual.SendHandlerMessage(new Look(Drawing(Color(Fill)), IsMoving, StillTime));
    }

    private static SKColor Color(IBrush? brush) => brush is ISolidColorBrush solid ? solid.Color.ToSKColor() : SKColor.Empty;

    private sealed record Look(Action<SKCanvas, double>? Draw, bool IsMoving, double StillTime)
    {
        public static Look Hidden { get; } = new(null, false, 0);
    }

    private sealed class Painter : CompositionCustomVisualHandler
    {
        private Look _look = Look.Hidden;
        private TimeSpan? _start;

        public override void OnMessage(object message)
        {
            var wasMoving = _look.IsMoving;
            _look = (Look)message;
            if (_look.IsMoving && !wasMoving)
            {
                RegisterForNextAnimationFrameUpdate();
            }

            Invalidate();
        }

        public override void OnAnimationFrameUpdate()
        {
            if (_look.IsMoving)
            {
                Invalidate();
                RegisterForNextAnimationFrameUpdate();
            }
        }

        public override void OnRender(ImmediateDrawingContext drawingContext)
        {
            if (_look.Draw is not { } draw || drawingContext.TryGetFeature<ISkiaSharpApiLeaseFeature>() is not { } skia)
            {
                return;
            }

            _start ??= CompositionNow;
            using var lease = skia.Lease();
            draw(lease.SkCanvas, _look.IsMoving ? (CompositionNow - _start.Value).TotalSeconds : _look.StillTime);
        }
    }
}
