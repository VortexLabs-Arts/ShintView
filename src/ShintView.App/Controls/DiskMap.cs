using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using ShintView.Core.Disk;

namespace ShintView.App.Controls;

public sealed class DiskMap : Control
{
    private const double LabelSize = 12;
    private const double LabelInset = 8;

    public static readonly StyledProperty<DiskTree?> TreeProperty =
        AvaloniaProperty.Register<DiskMap, DiskTree?>(nameof(Tree));

    public static readonly StyledProperty<int> FolderProperty =
        AvaloniaProperty.Register<DiskMap, int>(nameof(Folder));

    public static readonly StyledProperty<int> RevisionProperty =
        AvaloniaProperty.Register<DiskMap, int>(nameof(Revision));

    public static readonly StyledProperty<int?> SelectedProperty =
        AvaloniaProperty.Register<DiskMap, int?>(nameof(Selected), defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);

    public static readonly StyledProperty<Func<int, string>?> SizeTextProperty =
        AvaloniaProperty.Register<DiskMap, Func<int, string>?>(nameof(SizeText));

    public static readonly StyledProperty<Func<int, string>?> DescriptionProperty =
        AvaloniaProperty.Register<DiskMap, Func<int, string>?>(nameof(Description));

    public static readonly StyledProperty<Func<int, string>?> SmallItemsTextProperty =
        AvaloniaProperty.Register<DiskMap, Func<int, string>?>(nameof(SmallItemsText));

    private IReadOnlyList<Tile> _tiles = [];
    private Tile? _pointed;

    static DiskMap()
    {
        FocusableProperty.OverrideDefaultValue<DiskMap>(true);
        ClipToBoundsProperty.OverrideDefaultValue<DiskMap>(true);
        AffectsRender<DiskMap>(SelectedProperty, SizeTextProperty);
    }

    public event EventHandler<int>? Entered;

    public event EventHandler? Left;

    public DiskTree? Tree
    {
        get => GetValue(TreeProperty);
        set => SetValue(TreeProperty, value);
    }

    public int Folder
    {
        get => GetValue(FolderProperty);
        set => SetValue(FolderProperty, value);
    }

    public int Revision
    {
        get => GetValue(RevisionProperty);
        set => SetValue(RevisionProperty, value);
    }

    public int? Selected
    {
        get => GetValue(SelectedProperty);
        set => SetValue(SelectedProperty, value);
    }

    public Func<int, string>? SizeText
    {
        get => GetValue(SizeTextProperty);
        set => SetValue(SizeTextProperty, value);
    }

    public Func<int, string>? Description
    {
        get => GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }

    public Func<int, string>? SmallItemsText
    {
        get => GetValue(SmallItemsTextProperty);
        set => SetValue(SmallItemsTextProperty, value);
    }

    public IReadOnlyList<Tile> Tiles => _tiles;

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        if (Tree is not { } tree)
        {
            return;
        }

        var ink = Brush("Ink");
        var edge = new Pen(Brush("Line"), 1);
        foreach (var tile in _tiles)
        {
            var area = ToRect(tile.Bounds);
            if (tile.Kind == TileKind.OpenFolder)
            {
                context.DrawRectangle(Brush("Hover"), edge, area.Deflate(0.5), 2, 2);
                DrawLabel(context, $"{tree.Name(tile.Node)}  {SizeText?.Invoke(tile.Node)}", area.WithHeight(20), ink, isStrong: true);
                continue;
            }

            context.DrawRectangle(CategoryBrush(tile, tree), null, area, 2, 2);
            DrawTexts(context, tree, tile, area, ink);
        }

        DrawOutline(context, _pointed, new Pen(ink, 1));
        DrawOutline(context, SelectedTile(), new Pen(Brush("Accent"), 2));
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new ControlAutomationPeer(this);

    protected override Size ArrangeOverride(Size finalSize)
    {
        Arrange(finalSize);
        return finalSize;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TreeProperty || change.Property == FolderProperty || change.Property == RevisionProperty)
        {
            _pointed = null;
            Arrange(Bounds.Size);
            InvalidateVisual();
        }
        else if (change.Property == ThemeVariantScope.ActualThemeVariantProperty)
        {
            InvalidateVisual();
        }
        else if (change.Property == SelectedProperty)
        {
            AutomationProperties.SetHelpText(this, Selected is { } node ? Description?.Invoke(node) : null);
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        Point(TileAt(e.GetPosition(this)));
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        Point(null);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        if (TileAt(e.GetPosition(this)) is not { Kind: not TileKind.SmallItems } tile)
        {
            return;
        }

        SetCurrentValue(SelectedProperty, tile.Node);
        if (e.ClickCount == 2)
        {
            Enter(tile.Node);
        }

        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        switch (e.Key)
        {
            case Key.Enter when Selected is { } node:
                Enter(node);
                break;
            case Key.Back:
                Left?.Invoke(this, EventArgs.Empty);
                break;
            case Key.Left or Key.Up:
                Move(-1);
                break;
            case Key.Right or Key.Down:
                Move(1);
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private static Rect ToRect(TileBounds bounds) => new(bounds.X, bounds.Y, bounds.Width, bounds.Height);

    private void Arrange(Size size) => _tiles = Tree is { } tree
        ? TreemapLayout.Arrange(tree, Folder, size.Width, size.Height, TreemapOptions.Default)
        : [];

    private void Enter(int node)
    {
        if (Tree?.IsFolder(node) == true)
        {
            Entered?.Invoke(this, node);
        }
    }

    private void Move(int step)
    {
        if (Tree is not { } tree)
        {
            return;
        }

        var siblings = tree.Children(Selected is { } node and not DiskTree.Root ? tree.Parent(node) : Folder);
        if (siblings.Length == 0)
        {
            return;
        }

        var index = Selected is { } current ? siblings.IndexOf(current) : -1;
        SetCurrentValue(SelectedProperty, siblings[Math.Clamp(index + step, 0, siblings.Length - 1)]);
    }

    private Tile? TileAt(Point position)
    {
        for (var index = _tiles.Count - 1; index >= 0; index--)
        {
            if (_tiles[index].Bounds.Contains(position.X, position.Y))
            {
                return _tiles[index];
            }
        }

        return null;
    }

    private Tile? SelectedTile()
    {
        if (Tree is not { } tree || Selected is not { } selected)
        {
            return null;
        }

        for (var node = selected; node != Folder && node > DiskTree.Root; node = tree.Parent(node))
        {
            foreach (var tile in _tiles)
            {
                if (tile.Node == node && tile.Kind != TileKind.SmallItems)
                {
                    return tile;
                }
            }
        }

        return null;
    }

    private void Point(Tile? tile)
    {
        if (tile == _pointed)
        {
            return;
        }

        _pointed = tile;
        ToolTip.SetTip(this, tile switch
        {
            null => null,
            { Kind: TileKind.SmallItems } small => SmallItemsText?.Invoke(small.ItemCount),
            { } item => Description?.Invoke(item.Node),
        });
        InvalidateVisual();
    }

    private void DrawTexts(DrawingContext context, DiskTree tree, Tile tile, Rect area, IBrush ink)
    {
        var name = tile.Kind == TileKind.SmallItems ? SmallItemsText?.Invoke(tile.ItemCount) ?? "" : tree.Name(tile.Node);
        var top = new Rect(area.X, area.Y + 2, area.Width, Math.Min(area.Height - 2, 20));
        DrawLabel(context, name, top, ink, isStrong: false);
        if (area.Height >= 48 && tile.Kind == TileKind.Item)
        {
            DrawLabel(context, SizeText?.Invoke(tile.Node) ?? "", top.Translate(new Vector(0, 18)), ink, isStrong: false);
        }
    }

    private void DrawLabel(DrawingContext context, string text, Rect area, IBrush ink, bool isStrong)
    {
        var width = area.Width - (2 * LabelInset);
        if (width < 32 || area.Height < 16)
        {
            return;
        }

        var family = this.FindResource("InterFont") as FontFamily ?? FontFamily.Default;
        var typeface = new Typeface(family, weight: isStrong ? FontWeight.SemiBold : FontWeight.Normal);
        var label = new FormattedText(text, System.Globalization.CultureInfo.CurrentCulture, FlowDirection, typeface, LabelSize, ink)
        {
            MaxTextWidth = width,
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis,
        };
        context.DrawText(label, new Point(area.X + LabelInset, area.Y + ((area.Height - label.Height) / 2)));
    }

    private static void DrawOutline(DrawingContext context, Tile? tile, Pen pen)
    {
        if (tile is { } shown)
        {
            context.DrawRectangle(null, pen, ToRect(shown.Bounds).Deflate(pen.Thickness / 2), 2, 2);
        }
    }

    private IBrush CategoryBrush(Tile tile, DiskTree tree) =>
        tile.Kind == TileKind.SmallItems ? Brush("Line") : Brush($"Map.{tree.Category(tile.Node)}");

    private IBrush Brush(string key) =>
        this.TryFindResource(key, ActualThemeVariant, out var value) && value is IBrush brush ? brush : Brushes.Transparent;
}
