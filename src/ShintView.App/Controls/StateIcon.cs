using Avalonia;
using ShintView.Core.Alerts;

namespace ShintView.App.Controls;

public sealed class StateIcon : LineIcon
{
    public static readonly StyledProperty<AlertLevel> LevelProperty =
        AvaloniaProperty.Register<StateIcon, AlertLevel>(nameof(Level));

    public AlertLevel Level
    {
        get => GetValue(LevelProperty);
        set => SetValue(LevelProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(StateIcon);
}
