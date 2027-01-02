using Avalonia.Controls;
using Avalonia.Input.Platform;
using ShintView.App.ViewModels;

namespace ShintView.App.Views;

public sealed partial class AnswerView : UserControl
{
    public AnswerView()
    {
        InitializeComponent();
        Copy.Click += async (_, _) => await CopyAsync();
    }

    private async Task CopyAsync()
    {
        if (DataContext is AnswerViewModel { Parts: { } parts } && TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
        {
            await parts.CopyAsync(clipboard.SetTextAsync);
        }
    }
}
