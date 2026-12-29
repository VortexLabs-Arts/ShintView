using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using ShintView.App.ViewModels;

namespace ShintView.App.Views;

public sealed partial class DiskView : UserControl
{
    public static readonly TimeSpan Pace = TimeSpan.FromSeconds(5);

    private readonly DispatcherTimer _following;

    public DiskView()
    {
        _following = new DispatcherTimer(Pace, DispatcherPriority.Background, (_, _) => FollowPlace()) { IsEnabled = false };
        InitializeComponent();
        Map.Entered += (_, node) => Page?.OpenCommand.Execute(node);
        Map.Left += (_, _) => Page?.OpenParentCommand.Execute(null);
        Tree.DoubleTapped += (_, _) => OpenSelected();
        Tree.KeyDown += OnTreeKeyDown;
    }

    private DiskViewModel? Page => DataContext as DiskViewModel;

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

    // A new list of drives would close the one the user has open.
    private void FollowPlace()
    {
        if (!Chooser.IsDropDownOpen && TopLevel.GetTopLevel(this) is not Window { WindowState: WindowState.Minimized })
        {
            _ = Page?.RefreshPlaceAsync();
        }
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
