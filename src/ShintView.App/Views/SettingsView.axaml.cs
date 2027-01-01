using Avalonia.Controls;

namespace ShintView.App.Views;

public sealed partial class SettingsView : UserControl
{
    private static readonly Uri Source = new("https://github.com/VortexLabs-Arts/ShintView");
    private static readonly Uri Licenses = new("https://github.com/VortexLabs-Arts/ShintView/blob/master/THIRD_PARTY_NOTICES.md");

    public SettingsView()
    {
        InitializeComponent();
        SourceLink.Click += (_, _) => Open(Source);
        LicensesLink.Click += (_, _) => Open(Licenses);
    }

    private void Open(Uri address) => TopLevel.GetTopLevel(this)?.Launcher.LaunchUriAsync(address);
}
