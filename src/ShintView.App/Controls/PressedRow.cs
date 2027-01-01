using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace ShintView.App.Controls;

public static class PressedRow
{
    public static void WhenRowPressed(this ListBox list, Action<object?> open)
    {
        list.Tapped += (_, tap) => Open(tap.Source, open);

        // A list takes the Enter key for its selection.
        list.AddHandler(InputElement.KeyDownEvent, (_, press) =>
        {
            if (press.Key == Key.Enter)
            {
                Open(press.Source, open);
            }
        }, handledEventsToo: true);
    }

    private static void Open(object? source, Action<object?> open)
    {
        if (source is Visual visual
            && visual.FindAncestorOfType<Button>(includeSelf: true) is null
            && visual.FindAncestorOfType<ListBoxItem>(includeSelf: true) is { } row)
        {
            open(row.DataContext);
        }
    }
}
