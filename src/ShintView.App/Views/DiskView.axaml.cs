using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using ShintView.App.ViewModels;
using ShintView.Core.Settings;

namespace ShintView.App.Views;

public sealed partial class DiskView : UserControl
{
    public static readonly TimeSpan Pace = TimeSpan.FromSeconds(5);
    private const double SmallestPane = 240;
    private const double SplitterWidth = 16;

    private readonly DispatcherTimer _following;
    private DiskViewModel? _page;
    private bool _isSharing;

    public DiskView()
    {
        _following = new DispatcherTimer(Pace, DispatcherPriority.Background, (_, _) => FollowPlace()) { IsEnabled = false };
        InitializeComponent();
        Map.Entered += (_, node) => Page?.OpenCommand.Execute(node);
        Map.Left += (_, _) => Page?.OpenParentCommand.Execute(null);
        Tree.DoubleTapped += (_, _) => OpenSelected();
        Tree.AddHandler(KeyDownEvent, OnTreeKeyDown, RoutingStrategies.Tunnel);
        List.DoubleTapped += (_, _) => ShowOnMap();
        List.AddHandler(KeyDownEvent, (_, e) => e.Handled = e.Key == Key.Enter && e.Source is ListBoxItem && ShowOnMap(), RoutingStrategies.Tunnel);
        Panes.ColumnDefinitions[2].PropertyChanged += (_, e) => KeepShare(e);
        SearchBox.KeyDown += (_, e) => e.Handled = e.Key == Key.Escape && ClearSearch();
    }

    private DiskViewModel? Page => DataContext as DiskViewModel;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        _page?.PropertyChanged -= OnPageChanged;
        _page = Page;
        _page?.PropertyChanged += OnPageChanged;
        ShareRoom();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _following.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _following.Stop();
    }

    private void OnPageChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DiskViewModel.EnlargedPane))
        {
            ShareRoom();
        }
    }

    private void ShareRoom()
    {
        if (_page is not { } page)
        {
            return;
        }

        _isSharing = true;
        var (map, folders) = page.EnlargedPane switch
        {
            DiskPane.Map => (1, 0),
            DiskPane.Folders => (0, 1),
            _ => (page.MapPaneShare, 1 - page.MapPaneShare),
        };
        var columns = Panes.ColumnDefinitions;
        var isShared = page.EnlargedPane == DiskPane.None;
        (columns[0].MinWidth, columns[2].MinWidth) = isShared ? (SmallestPane, SmallestPane) : (0, 0);
        columns[0].Width = new GridLength(map, GridUnitType.Star);
        columns[1].Width = new GridLength(isShared ? SplitterWidth : 0);
        columns[2].Width = new GridLength(folders, GridUnitType.Star);
        Splitter.IsVisible = isShared;
        _isSharing = false;
    }

    private void KeepShare(AvaloniaPropertyChangedEventArgs e)
    {
        if (!_isSharing && e.Property == ColumnDefinition.WidthProperty && _page is { EnlargedPane: DiskPane.None } page)
        {
            var (map, folders) = (Panes.ColumnDefinitions[0].Width.Value, Panes.ColumnDefinitions[2].Width.Value);
            page.MapPaneShare = map / (map + folders);
        }
    }

    // A new list of drives would close the one the user has open.
    private void FollowPlace()
    {
        if (!Chooser.IsDropDownOpen && TopLevel.GetTopLevel(this) is not Window { WindowState: WindowState.Minimized })
        {
            _ = Page?.RefreshPlaceAsync();
        }
    }

    private bool ShowOnMap()
    {
        if (List.SelectedItem is not FoundRow row || Page is not { } page)
        {
            return false;
        }

        page.ShowOnMapCommand.Execute(row);
        return true;
    }

    private bool ClearSearch()
    {
        Page?.ClearSearchCommand.Execute(null);
        return true;
    }

    private void OpenSelected()
    {
        if (Page is { SelectedRow: { IsFolder: true } row } page)
        {
            page.OpenCommand.Execute(row.Node);
        }
    }

    private void OnTreeKeyDown(object? sender, KeyEventArgs e)
    {
        if (Page is not { SelectedRow: { } row } page)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Enter:
                OpenSelected();
                break;
            case Key.Back:
                page.OpenParentCommand.Execute(null);
                break;
            case Key.Right when row is { IsFolder: true, IsExpanded: false }:
            case Key.Left when row.IsExpanded:
                page.ToggleCommand.Execute(row);
                break;
            default:
                return;
        }

        e.Handled = true;
    }
}
