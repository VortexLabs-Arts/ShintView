using Avalonia.Controls;
using ShintView.App.Controls;
using ShintView.App.ViewModels;

namespace ShintView.App.Views;

public sealed partial class ProgramsView : UserControl
{
    public ProgramsView()
    {
        InitializeComponent();
        List.PropertyChanged += (_, change) =>
        {
            if (change.Property == IsPointerOverProperty || change.Property == IsKeyboardFocusWithinProperty)
            {
                KeepRowsInPlace();
            }
        };
        List.WhenRowPressed(row =>
        {
            if (row is ProgramSlot { Content.IsGroup: true } slot)
            {
                _ = (DataContext as ProgramsViewModel)?.OpenSheetAsync(slot.Content.Id);
            }
        });
        DetachedFromVisualTree += (_, _) => KeepRowsInPlace(false);
    }

    private void KeepRowsInPlace() => KeepRowsInPlace(List.IsPointerOver || List.IsKeyboardFocusWithin);

    private void KeepRowsInPlace(bool keeps)
    {
        if (DataContext is ProgramsViewModel programs)
        {
            programs.KeepsOrder = keeps;
        }
    }
}
