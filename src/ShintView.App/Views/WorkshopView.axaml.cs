using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using ShintView.App.Theme;
using ShintView.App.ViewModels;
using ShintView.Core.Widgets;

namespace ShintView.App.Views;

public sealed partial class WorkshopView : UserControl
{
    private const double DragDistance = 8;

    private WorkshopViewModel? _workshop;
    private BlockKind? _pressedTool;
    private Point _pressedAt;

    public WorkshopView()
    {
        InitializeComponent();
        Board.ZoomChanged += zoom => Zoom.LayoutTransform = new ScaleTransform(zoom, zoom);
        OpenFile.Click += async (_, _) => await ImportAsync();
        SaveFile.Click += async (_, _) => await ExportAsync();
        PickPicture.Click += async (_, _) => await PickPictureAsync();
        Tools.AddHandler(PointerPressedEvent, OnToolPressed, RoutingStrategies.Tunnel);
        Tools.AddHandler(PointerMovedEvent, OnToolMoved, RoutingStrategies.Tunnel);
        Tools.AddHandler(PointerReleasedEvent, (_, _) => _pressedTool = null, RoutingStrategies.Tunnel);
        AddHandler(KeyDownEvent, OnShortcut);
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
    }

    private void OnWorkshopChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WorkshopViewModel.BackdropIndex))
        {
            PaintDesk();
        }
    }

    private void PaintDesk() => Desk.Background = Backdrops.At(_workshop?.BackdropIndex ?? 0);

    private void OnMore(object? sender, RoutedEventArgs e) => _workshop?.Block.ShowsMore ^= true;

    private void OnToolPressed(object? sender, PointerPressedEventArgs e)
    {
        _pressedTool = ((e.Source as Visual)?.FindAncestorOfType<Button>(includeSelf: true)?.DataContext as BlockTool)?.Kind;
        _pressedAt = e.GetPosition(this);
    }

    private void OnToolMoved(object? sender, PointerEventArgs e)
    {
        var moved = e.GetPosition(this) - _pressedAt;
        if (_pressedTool is { } kind && new Vector(moved.X, moved.Y).Length > DragDistance && Board.TakeNew(kind, e))
        {
            _pressedTool = null;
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
        if (await OpenAsync(new FilePickerFileType(Texts.Current["block.picture"]) { Patterns = ["*.png", "*.jpg", "*.jpeg"], MimeTypes = ["image/png", "image/jpeg"] }) is { } file)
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
