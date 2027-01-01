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
    private const double LabelInset = 8;
    private const double Rounding = 6;
    private const double FullColor = 0.12;

    public const double FaintestColor = 0.85;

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

    public static readonly StyledProperty<Func<int, string>?> ShareTextProperty =
        AvaloniaProperty.Register<DiskMap, Func<int, string>?>(nameof(ShareText));

    public static readonly StyledProperty<Func<Tile, IReadOnlyList<string>>?> SmallItemsTextProperty =
        AvaloniaProperty.Register<DiskMap, Func<Tile, IReadOnlyList<string>>?>(nameof(SmallItemsText));

    // Counts the folders opened. The window lets it glide to the next number only when Windows wants animations.
    public static readonly StyledProperty<double> OpeningsProperty =
        AvaloniaProperty.Register<DiskMap, double>(nameof(Openings));

    private IReadOnlyList<Tile> _tiles = [];
    private Rect _origin;
    private int _openings;
    private Tile? _pointed;
    private Tile? _pressed;

    static DiskMap()
    {
        FocusableProperty.OverrideDefaultValue<DiskMap>(true);
        ClipToBoundsProperty.OverrideDefaultValue<DiskMap>(true);
        AffectsRender<DiskMap>(SelectedProperty, SizeTextProperty, OpeningsProperty);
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

    public Func<int, string>? ShareText
    {
        get => GetValue(ShareTextProperty);
        set => SetValue(ShareTextProperty, value);
    }

    public Func<Tile, IReadOnlyList<string>>? SmallItemsText
    {
        get => GetValue(SmallItemsTextProperty);
        set => SetValue(SmallItemsTextProperty, value);
    }

    public double Openings
    {
        get => GetValue(OpeningsProperty);
        set => SetValue(OpeningsProperty, value);
    }

    public IReadOnlyList<Tile> Tiles => _tiles;

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        if (Tree is not { } tree)
        {
            return;
        }

        var progress = Math.Clamp(1 - (_openings - Openings), 0, 1);
        using (context.PushTransform(Between(_origin, new Rect(Bounds.Size), progress)))
        using (context.PushOpacity(progress))
        {
            DrawTiles(context, tree);
        }
    }

    private void DrawTiles(DrawingContext context, DiskTree tree)
    {
        var ink = Brush("Ink");
        var soft = Brush("InkSoft");
        var frame = Brush("Line");
        var whole = Bounds.Width * Bounds.Height;
        foreach (var tile in _tiles)
        {
            var area = ToRect(tile.Bounds);
            switch (tile.Kind)
            {
                case TileKind.OpenFolder:
                    context.DrawRectangle(Brush("Hover"), new Pen(frame, 1), area.Deflate(0.5), Rounding + 2, Rounding + 2);
                    DrawHeader(context, tree, tile, area, ink, soft);
                    break;
                case TileKind.SmallItems:
                    context.DrawRectangle(null, new Pen(Brush("FieldLine"), 1, DashStyle.Dash), area.Deflate(0.5), Rounding, Rounding);
                    DrawFirstThatFits(context, SmallItemsText?.Invoke(tile) ?? [], area, soft);
                    break;
                default:
                    // The biggest tiles keep the full colour, so the eye goes to them first.
                    using (context.PushOpacity(FaintestColor + ((1 - FaintestColor) * Math.Min(1, tile.Bounds.Area / whole / FullColor))))
                    {
                        context.DrawRectangle(Brush($"Map.{tree.Category(tile.Node)}"), null, area, Rounding, Rounding);
                    }

                    DrawTexts(context, tree, tile, area, ink);
                    break;
            }
        }

        DrawOutline(context, _pointed, Brush("Ink"), 2);
        DrawOutline(context, SelectedTile(), Brush("Accent"), 3);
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
            var before = _tiles;
            Point(null);
            Arrange(Bounds.Size);
            if (change.Property == FolderProperty && Tree is { } tree)
            {
                Open(tree, change.GetOldValue<int>(), before);
            }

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

        // The details shown by the first click may move the tiles: the second one still means the same tile.
        _pressed = e.ClickCount == 2 && _pressed is not null ? _pressed : TileAt(e.GetPosition(this));
        if (_pressed is not { } tile)
        {
            return;
        }

        SetCurrentValue(SelectedProperty, tile.Kind == TileKind.SmallItems ? tile.Last : tile.Node);
        if (e.ClickCount == 2 && tile.Kind != TileKind.SmallItems)
        {
            Enter(tile.Last);
        }

        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        switch (e.Key)
        {
            case Key.Enter when Selected is { } node:
                Enter(SelectedTile() is { } tile && tile.Node == node ? tile.Last : node);
                break;
            case Key.Back:
                Left?.Invoke(this, EventArgs.Empty);
                break;
            case Key.Left:
                Move(-1, 0);
                break;
            case Key.Right:
                Move(1, 0);
                break;
            case Key.Up:
                Move(0, -1);
                break;
            case Key.Down:
                Move(0, 1);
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

    // Entering grows from the tile of the folder. Going back shrinks to it.
    private void Open(DiskTree tree, int previous, IReadOnlyList<Tile> before)
    {
        var whole = new Rect(Bounds.Size);
        _origin = whole;
        if (whole.Width > 0 && whole.Height > 0)
        {
            if (IsInside(tree, Folder, previous) && TileOf(tree, Folder, previous, before) is { } entered)
            {
                _origin = ToRect(entered.Bounds);
            }
            else if (IsInside(tree, previous, Folder) && TileOf(tree, previous, Folder, _tiles) is { } left)
            {
                _origin = whole.TransformToAABB(Between(ToRect(left.Bounds), whole, 0).Invert());
            }
        }

        SetValue(OpeningsProperty, ++_openings);
    }

    private static Matrix Between(Rect from, Rect to, double progress)
    {
        if (progress == 1 || to.Width <= 0 || to.Height <= 0)
        {
            return Matrix.Identity;
        }

        double At(double start, double end) => start + ((end - start) * progress);

        return Matrix.CreateScale(At(from.Width, to.Width) / to.Width, At(from.Height, to.Height) / to.Height)
            * Matrix.CreateTranslation(At(from.X, to.X), At(from.Y, to.Y));
    }

    private void Enter(int node)
    {
        if (Tree?.IsFolder(node) == true)
        {
            Entered?.Invoke(this, node);
        }
    }

    private void Move(int right, int down)
    {
        var tiles = _tiles.Where(tile => tile.Kind == TileKind.Item).ToArray();
        if (tiles.Length == 0)
        {
            return;
        }

        if (SelectedTile() is not { } current)
        {
            SetCurrentValue(SelectedProperty, tiles[0].Node);
            return;
        }

        var from = ToRect(current.Bounds);
        var next = tiles
            .Select(tile => (tile.Node, Area: ToRect(tile.Bounds)))
            .Select(tile => (
                tile.Node,
                Ahead: right != 0 ? right * (tile.Area.Center.X - from.Center.X) : down * (tile.Area.Center.Y - from.Center.Y),
                IsBeyond: right > 0 ? tile.Area.X >= from.Right : right < 0 ? tile.Area.Right <= from.X
                    : down > 0 ? tile.Area.Y >= from.Bottom : tile.Area.Bottom <= from.Y,
                Aside: right != 0
                    ? Math.Max(0, Math.Max(tile.Area.Y - from.Bottom, from.Y - tile.Area.Bottom))
                    : Math.Max(0, Math.Max(tile.Area.X - from.Right, from.X - tile.Area.Right))))
            .Where(tile => tile.IsBeyond)
            .OrderBy(tile => tile.Aside > 0)
            .ThenBy(tile => tile.Ahead + tile.Aside)
            .ToArray();
        if (next.Length > 0)
        {
            SetCurrentValue(SelectedProperty, next[0].Node);
        }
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

    private Tile? SelectedTile() => Tree is { } tree && Selected is { } selected ? TileOf(tree, selected, Folder, _tiles) : null;

    private static Tile? TileOf(DiskTree tree, int wanted, int folder, IReadOnlyList<Tile> tiles)
    {
        if (!IsInside(tree, wanted, folder))
        {
            return null;
        }

        for (var node = wanted; node != folder; node = tree.Parent(node))
        {
            foreach (var tile in tiles)
            {
                if (tile.Kind != TileKind.SmallItems && (tile.Node == node || tile.Last == node))
                {
                    return tile.Kind == TileKind.OpenFolder && !IsInside(tree, tile.Last, wanted) ? SmallItemsOf(tile.Node) ?? tile : tile;
                }
            }
        }

        return SmallItemsOf(folder);

        Tile? SmallItemsOf(int owner)
        {
            foreach (var tile in tiles)
            {
                if (tile.Kind == TileKind.SmallItems && tile.Node == owner)
                {
                    return tile;
                }
            }

            return null;
        }
    }

    private static bool IsInside(DiskTree tree, int node, int folder)
    {
        while (node > folder)
        {
            node = tree.Parent(node);
        }

        return node == folder;
    }

    private void Point(Tile? tile)
    {
        if (tile == _pointed)
        {
            return;
        }

        _pointed = tile;
        Cursor = tile is { Kind: TileKind.SmallItems } or { Kind: TileKind.OpenFolder } || (tile is { } pointed && Tree?.IsFolder(pointed.Node) == true)
            ? new Cursor(StandardCursorType.Hand) : null;
        ToolTip.SetTip(this, tile switch
        {
            null => null,
            { Kind: TileKind.SmallItems } small => SmallItemsText?.Invoke(small)[0],
            { } item => Description?.Invoke(item.Node),
        });
        InvalidateVisual();
    }

    private void DrawHeader(DrawingContext context, DiskTree tree, Tile tile, Rect area, IBrush ink, IBrush soft)
    {
        var header = area.WithHeight(TreemapOptions.Default.HeaderHeight);
        var size = Label(SizeText?.Invoke(tile.Node) ?? "", 12, soft);
        var free = header.Width - (3 * LabelInset) - size.Width;
        if (free < 80)
        {
            DrawFirstThatFits(context, PathOf(tree, tile), header, ink, FontWeight.SemiBold);
            return;
        }

        context.DrawText(size, new Point(header.Right - LabelInset - size.Width, header.Center.Y - (size.Height / 2)));
        DrawFirstThatFits(context, PathOf(tree, tile), header.WithWidth(free + (2 * LabelInset)), ink, FontWeight.SemiBold);
    }

    // The whole path when it fits. The second name says more than the first: « Steam » rather than « Program Files ».
    private static List<string> PathOf(DiskTree tree, Tile tile)
    {
        var names = new List<string> { tree.Name(tile.Node) };
        for (var node = tile.Last; node != tile.Node; node = tree.Parent(node))
        {
            names.Insert(1, tree.Name(node));
        }

        return names switch
        {
            [_] => names,
            [var first, var second] => [$"{first} › {second}", $"… › {second}", $"{first} › …"],
            [var first, var second, ..] => [string.Join(" › ", names), $"{first} › {second} › …", $"… › {second} › …", $"{first} › …"],
            _ => [],
        };
    }

    private void DrawTexts(DrawingContext context, DiskTree tree, Tile tile, Rect area, IBrush ink)
    {
        var name = tree.Name(tile.Node);
        var size = SizeText?.Invoke(tile.Node) ?? "";
        if (area.Height < 44)
        {
            DrawFirstThatFits(context, [$"{name}   {size}", name], area, ink);
            return;
        }

        var isBig = area is { Width: >= 128, Height: >= 96 };
        var isMedium = area is { Width: >= 88, Height: >= 52 };
        var width = area.Width - (2 * LabelInset);
        FormattedText[] lines =
        [
            Label(name, isBig ? 16 : isMedium ? 14 : 12, ink, isMedium ? FontWeight.SemiBold : FontWeight.Normal, width),
            Label(size, isBig ? 14 : 12, ink, maximum: width),
            .. isBig ? (FormattedText[])[Label(ShareText?.Invoke(tile.Node) ?? "", 12, ink, maximum: width)] : [],
        ];
        var y = area.Y + (isMedium ? LabelInset : 4);
        foreach (var line in lines)
        {
            context.DrawText(line, new Point(area.X + LabelInset, y));
            y += line.Height + 2;
        }
    }

    private void DrawFirstThatFits(DrawingContext context, IReadOnlyList<string> texts, Rect area, IBrush ink, FontWeight weight = FontWeight.Normal)
    {
        var width = area.Width - (2 * LabelInset);
        var label = texts.Select(text => Label(text, 12, ink, weight)).FirstOrDefault(label => label.Width <= width)
            ?? Label(texts is [.., var shortest] ? shortest : "", 12, ink, weight, width);
        context.DrawText(label, new Point(area.X + LabelInset, area.Center.Y - (label.Height / 2)));
    }

    private FormattedText Label(string text, double size, IBrush ink, FontWeight weight = FontWeight.Normal, double maximum = double.PositiveInfinity)
    {
        var family = this.FindResource("InterFont") as FontFamily ?? FontFamily.Default;
        return new FormattedText(text, System.Globalization.CultureInfo.CurrentCulture, FlowDirection, new Typeface(family, weight: weight), size, ink)
        {
            MaxTextWidth = Math.Max(1, maximum),
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis,
        };
    }

    // The thin line of the background keeps the outline visible on every colour.
    private void DrawOutline(DrawingContext context, Tile? tile, IBrush brush, double thickness)
    {
        if (tile is { } shown)
        {
            var area = ToRect(shown.Bounds);
            context.DrawRectangle(null, new Pen(Brush("Ground"), 1), area.Deflate(thickness + 0.5), Rounding - thickness, Rounding - thickness);
            context.DrawRectangle(null, new Pen(brush, thickness), area.Deflate(thickness / 2), Rounding, Rounding);
        }
    }

    private IBrush Brush(string key) =>
        this.TryFindResource(key, ActualThemeVariant, out var value) && value is IBrush brush ? brush : Brushes.Transparent;
}
