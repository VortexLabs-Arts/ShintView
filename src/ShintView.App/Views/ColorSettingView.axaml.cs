using Avalonia.Automation;
using Avalonia.Controls;
using ShintView.App.ViewModels;

namespace ShintView.App.Views;

public sealed partial class ColorSettingView : UserControl
{
    public ColorSettingView()
    {
        InitializeComponent();
        Field.Picked += (_, color) =>
        {
            if (DataContext is ColorSettingViewModel setting)
            {
                setting.Pick(setting.Shade.H, color.Saturation, color.Brightness);
            }
        };
        Choices[!AutomationProperties.NameProperty] = this[!AutomationProperties.NameProperty];
    }
}
