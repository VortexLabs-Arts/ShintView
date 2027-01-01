using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using ShintView.App.ViewModels;

namespace ShintView.App.Views;

public sealed partial class DialogView : UserControl
{
    public DialogView()
    {
        InitializeComponent();
        CopyButton.Click += async (_, _) => await CopyAsync();
    }

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        (SearchField.IsVisible ? (Control)SearchField : CancelButton.IsVisible ? CancelButton : ConfirmButton).Focus();
    }

    private async Task CopyAsync()
    {
        if (DataContext is DialogViewModel dialog && TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
        {
            await dialog.CopyAsync(clipboard.SetTextAsync);
        }
    }
}
