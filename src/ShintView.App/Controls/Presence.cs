using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace ShintView.App.Controls;

/// <summary>Tells when a control placed on a screen is shown or hidden, by itself or by anything that holds it.</summary>
internal sealed class Presence
{
    private readonly Visual _control;
    private readonly Visual[] _holders;
    private readonly Action _changed;

    public Presence(Visual control, Action changed)
    {
        _control = control;
        _changed = changed;
        _holders = [.. control.GetSelfAndVisualAncestors()];
        foreach (var holder in _holders)
        {
            holder.PropertyChanged += OnChanged;
        }
    }

    public bool IsShown => _holders.All(holder => holder.IsVisible);

    public bool IsMinimized => TopLevel.GetTopLevel(_control) is Window { WindowState: WindowState.Minimized };

    public void Forget()
    {
        foreach (var holder in _holders)
        {
            holder.PropertyChanged -= OnChanged;
        }
    }

    private void OnChanged(object? sender, AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == Visual.IsVisibleProperty || change.Property == Window.WindowStateProperty)
        {
            _changed();
        }
    }
}
