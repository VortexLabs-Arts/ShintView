using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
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
        List.Tapped += (_, tap) => OpenSheet(tap.Source);
        List.KeyDown += (_, press) =>
        {
            if (press.Key == Key.Enter)
            {
                OpenSheet(press.Source);
            }
        };
        DetachedFromVisualTree += (_, _) => KeepRowsInPlace(false);
    }

    private void OpenSheet(object? source)
    {
        if (source is Visual visual
            && visual.FindAncestorOfType<Button>(includeSelf: true) is null
            && visual.FindAncestorOfType<ListBoxItem>(includeSelf: true)?.DataContext is ProgramSlot { Content.IsGroup: true } slot)
        {
            _ = (DataContext as ProgramsViewModel)?.OpenSheetAsync(slot.Content.Id);
        }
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
