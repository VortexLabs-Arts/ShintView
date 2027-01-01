using Avalonia.Controls;
using Avalonia.VisualTree;
using ShintView.App.Controls;
using ShintView.App.ViewModels;

namespace ShintView.App.Views;

public sealed partial class InstalledView : UserControl
{
    public InstalledView()
    {
        InitializeComponent();
        List.WhenRowPressed(row =>
        {
            if (row is InstalledSlot slot && this.FindAncestorOfType<ProgramsView>()?.DataContext is ProgramsViewModel programs)
            {
                _ = programs.OpenSheetAsync(slot.Content.Application);
            }
        });
    }
}
