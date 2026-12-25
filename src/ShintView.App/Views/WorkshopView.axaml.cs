using System.ComponentModel;
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ShintView.App.Theme;
using ShintView.App.ViewModels;
using ShintView.Core.Widgets;

namespace ShintView.App.Views;

public sealed partial class WorkshopView : UserControl
{
    private const double DragDistance = 8;

    public static readonly StyledProperty<bool> MovesPreviewsProperty =
        AvaloniaProperty.Register<WorkshopView, bool>(nameof(MovesPreviews), true);

    private WorkshopViewModel? _workshop;
    private readonly DispatcherTimer _motion = new() { Interval = TimeSpan.FromMilliseconds(66) };
    private readonly Stopwatch _elapsed = Stopwatch.StartNew();
    private WidgetPiece? _pressedPiece;
    private Point _pressedAt;

    public WorkshopView()
    {
        InitializeComponent();
        Board.FrameChanged += PlaceWidget;
        _motion.Tick += (_, _) => MovePreviews();
        OpenFile.Click += async (_, _) => await ImportAsync();
        SaveFile.Click += async (_, _) => await ExportAsync();
        PickPicture.Click += async (_, _) => await PickPictureAsync();
        Pieces.AddHandler(PointerPressedEvent, OnPiecePressed, RoutingStrategies.Tunnel);
        Pieces.AddHandler(PointerMovedEvent, OnPieceMoved, RoutingStrategies.Tunnel);
        Pieces.AddHandler(PointerReleasedEvent, (_, _) => _pressedPiece = null, RoutingStrategies.Tunnel);
        AddHandler(KeyDownEvent, OnShortcut);
    }

    public bool MovesPreviews
    {
        get => GetValue(MovesPreviewsProperty);
        set => SetValue(MovesPreviewsProperty, value);
    }

    private static FilePickerFileType DesignFiles => new(Texts.Current["workshop.file"]) { Patterns = [$"*.{DesignFile.Extension}"] };

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        _workshop?.PropertyChanged -= OnWorkshopChanged;
        _workshop = DataContext as WorkshopViewModel;
        _workshop?.PropertyChanged += OnWorkshopChanged;
        _workshop?.BackdropIndex = Backdrops.For(ActualThemeVariant);
        PaintDesk();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _workshop?.BackdropIndex = Backdrops.For(ActualThemeVariant);
        _motion.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _motion.Stop();
    }

    private void MovePreviews()
    {
        if (MovesPreviews && _workshop is { IsEditing: true, PanelIndex: (int)WorkshopPanel.Catalogue })
        {
            _workshop.Catalogue.Move(_elapsed.Elapsed.TotalSeconds);
        }
    }

    private void PlaceWidget()
    {
        const double border = 1;
        Zoom.LayoutTransform = new ScaleTransform(Board.ZoomFactor, Board.ZoomFactor);
        Zoom.Margin = new Thickness(Board.Origin.X - (border * Board.ZoomFactor), Board.Origin.Y - (border * Board.ZoomFactor), 0, 0);
    }

    private void OnWorkshopChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WorkshopViewModel.BackdropIndex))
        {
            PaintDesk();
        }
    }

    private void PaintDesk() => Desk.Background = Backdrops.At(_workshop?.BackdropIndex ?? 0);

    private void OnMore(object? sender, RoutedEventArgs e) => _workshop?.Piece.ShowsMore ^= true;

    private void OnAdvanced(object? sender, RoutedEventArgs e) => _workshop?.States.IsOpen ^= true;

    private void OnPiecePressed(object? sender, PointerPressedEventArgs e)
    {
        _pressedPiece = e.Pointer.Type == PointerType.Mouse
            ? ((e.Source as Visual)?.FindAncestorOfType<Button>(includeSelf: true)?.DataContext as CataloguePiece)?.Piece
            : null;
        _pressedAt = e.GetPosition(this);
    }

    private void OnPieceMoved(object? sender, PointerEventArgs e)
    {
        var moved = e.GetPosition(this) - _pressedAt;
        if (_pressedPiece is { } piece && new Vector(moved.X, moved.Y).Length > DragDistance && Board.TakeNew(piece, e))
        {
            _pressedPiece = null;
            e.Handled = true;
        }
    }

    private void OnShortcut(object? sender, KeyEventArgs e)
    {
        if (_workshop is not { IsEditing: true } workshop || e.Source is TextBox || !e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            return;
        }

        var command = (e.Key, e.KeyModifiers.HasFlag(KeyModifiers.Shift)) switch
        {
            (Key.Z, false) => workshop.UndoCommand,
            (Key.Z, true) or (Key.Y, false) => workshop.RedoCommand,
            (Key.D, false) => workshop.DuplicateCommand,
            _ => null,
        };
        if (command is not null)
        {
            command.Execute(null);
            e.Handled = true;
        }
    }

    private async Task PickPictureAsync()
    {
        if (await OpenAsync(new FilePickerFileType(Texts.Current["look.picture"]) { Patterns = ["*.png", "*.jpg", "*.jpeg"], MimeTypes = ["image/png", "image/jpeg"] }) is { } file)
        {
            await using var stream = file;
            _workshop?.UsePicture(await WidgetPicture.ImportAsync(stream));
        }
    }

    private async Task ImportAsync()
    {
        if (await OpenAsync(DesignFiles) is { } file)
        {
            await using var stream = file;
            _workshop?.Import(await DesignFile.ReadTextAsync(stream));
        }
    }

    private async Task ExportAsync()
    {
        if (_workshop is not { } workshop || TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
        {
            return;
        }

        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = $"widget.{DesignFile.Extension}",
            DefaultExtension = DesignFile.Extension,
            FileTypeChoices = [DesignFiles],
        });
        if (file is not null)
        {
            await using var stream = await file.OpenWriteAsync();
            await using var writer = new StreamWriter(stream);
            await writer.WriteAsync(workshop.Export());
        }
    }

    private async Task<Stream?> OpenAsync(FilePickerFileType type)
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
        {
            return null;
        }

        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions { FileTypeFilter = [type] });
        return files.Count == 1 ? await files[0].OpenReadAsync() : null;
    }
}
