using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.VisualTree;
using ShintView.App.Theme;
using ShintView.App.ViewModels;
using ShintView.Core.Widgets;

namespace ShintView.App.Views;

public sealed partial class WidgetEditorView : UserControl
{
    private WidgetEditorViewModel? _editor;
    private WidgetValueRow? _dragged;

    public WidgetEditorView()
    {
        InitializeComponent();
        Values.PointerPressed += OnPressed;
        Values.PointerMoved += OnMoved;
        Values.PointerReleased += (_, _) => _dragged = null;
        Backdrops.SelectionChanged += (_, _) => PaintDesk();
    }

    public void ShowBackdrop(int index) => Backdrops.SelectedIndex = index;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (Backdrops.SelectedIndex < 0)
        {
            ShowBackdrop(ActualThemeVariant == ThemeVariant.Light ? 0 : 1);
        }
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        _editor?.PropertyChanged -= OnEditorChanged;
        _editor = DataContext as WidgetEditorViewModel;
        _editor?.PropertyChanged += OnEditorChanged;
        PlacePreview();
    }

    private void OnEditorChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WidgetEditorViewModel.DraftPlace))
        {
            PlacePreview();
        }
    }

    private void PaintDesk() => Desk.Background = Backdrops.SelectedIndex switch
    {
        0 => new SolidColorBrush(Color.Parse(WidgetColors.Named("Hover", ThemeVariant.Light))),
        1 => new SolidColorBrush(Color.Parse(WidgetColors.Named("Ground", ThemeVariant.Dark))),
        _ => new ImageBrush(new Bitmap(AssetLoader.Open(new Uri("avares://ShintView/Assets/Backdrop.jpg"))))
        {
            Stretch = Stretch.UniformToFill,
        },
    };

    private void PlacePreview()
    {
        if (_editor?.DraftPlace.Corner is not { } corner)
        {
            return;
        }

        if (corner == WidgetCorner.Free)
        {
            PreviewBox.HorizontalAlignment = HorizontalAlignment.Center;
            PreviewBox.VerticalAlignment = VerticalAlignment.Center;
            return;
        }

        PreviewBox.HorizontalAlignment = corner is WidgetCorner.TopLeft or WidgetCorner.BottomLeft
            ? HorizontalAlignment.Left
            : HorizontalAlignment.Right;
        PreviewBox.VerticalAlignment = corner is WidgetCorner.TopLeft or WidgetCorner.TopRight
            ? VerticalAlignment.Top
            : VerticalAlignment.Bottom;
    }

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        var grip = (e.Source as Visual)?.FindAncestorOfType<Border>(includeSelf: true);
        if (grip?.Classes.Contains("grip") == true && grip.DataContext is WidgetValueRow row)
        {
            _dragged = row;
            e.Pointer.Capture(Values);
            e.Handled = true;
        }
    }

    private void OnMoved(object? sender, PointerEventArgs e)
    {
        if (_dragged is not { } row || _editor is not { } editor || Values.Bounds.Height <= 0)
        {
            return;
        }

        var rowHeight = Values.Bounds.Height / editor.Values.Count;
        var position = Math.Clamp((int)(e.GetPosition(Values).Y / rowHeight), 0, editor.Values.Count - 1);
        if (editor.Values[position] != row)
        {
            editor.Move(row, position);
        }
    }
}
