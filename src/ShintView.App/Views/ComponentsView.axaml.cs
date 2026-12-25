using Avalonia.Controls;
using Avalonia.Input.Platform;
using ShintView.App.ViewModels;

namespace ShintView.App.Views;

public sealed partial class ComponentsView : UserControl
{
    private static readonly TimeSpan ThanksTime = TimeSpan.FromSeconds(3);

    public ComponentsView()
    {
        InitializeComponent();
        Copy.Click += async (_, _) => await CopyAsync();
    }

    private async Task CopyAsync()
    {
        if (DataContext is ComponentsViewModel components && TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(components.Sheet);
            components.WasCopied = true;
            await Task.Delay(ThanksTime);
            components.WasCopied = false;
        }
    }
}
