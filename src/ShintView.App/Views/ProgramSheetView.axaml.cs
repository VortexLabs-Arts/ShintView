using Avalonia;
using Avalonia.Controls;

namespace ShintView.App.Views;

public sealed partial class ProgramSheetView : UserControl
{
    public ProgramSheetView() => InitializeComponent();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Back.Focus();
    }
}
