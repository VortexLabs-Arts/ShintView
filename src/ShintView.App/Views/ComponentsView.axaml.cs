using Avalonia.Controls;
using Avalonia.Input.Platform;
using ShintView.App.ViewModels;

namespace ShintView.App.Views;

public sealed partial class ComponentsView : UserControl
{
    public ComponentsView()
    {
        InitializeComponent();
        Copy.Click += async (_, _) => await CopyAsync();
    }

    private async Task CopyAsync()
    {
        if (DataContext is ComponentsViewModel components && TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
        {
            await components.CopyAsync(clipboard.SetTextAsync);
        }
    }
}
