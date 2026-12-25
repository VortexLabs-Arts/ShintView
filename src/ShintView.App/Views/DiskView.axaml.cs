using Avalonia.Controls;
using Avalonia.Input;
using ShintView.App.ViewModels;

namespace ShintView.App.Views;

public sealed partial class DiskView : UserControl
{
    public DiskView()
    {
        InitializeComponent();
        Map.Entered += (_, node) => Page?.OpenCommand.Execute(node);
        Map.Left += (_, _) => Page?.OpenParentCommand.Execute(null);
        Tree.DoubleTapped += (_, _) => OpenSelected();
        Tree.KeyDown += OnTreeKeyDown;
    }

    private DiskViewModel? Page => DataContext as DiskViewModel;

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
