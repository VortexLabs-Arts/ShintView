using Avalonia;
using Avalonia.Controls;

namespace ShintView.App.Views;

public sealed partial class DialogView : UserControl
{
    public DialogView() => InitializeComponent();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        (CancelButton.IsVisible ? CancelButton : ConfirmButton).Focus();
    }
}
