using System.ComponentModel;
using System.Diagnostics;
using ShintView.Core.Services;

namespace ShintView.Windows.Desktop;

public sealed class WindowsPages : IWindowsPages
{
    public void Open(WindowsPage page)
    {
        try
        {
            Process.Start(new ProcessStartInfo(AddressOf(page)) { UseShellExecute = true })?.Dispose();
        }
        catch (Win32Exception error)
        {
            Trace.TraceWarning("The page {0} of Windows cannot be opened: {1}", page, error.Message);
        }
    }

    private static string AddressOf(WindowsPage page) => page switch
    {
        WindowsPage.Display => "ms-settings:display-advanced",
        WindowsPage.Cable => "ms-settings:network-ethernet",
        WindowsPage.Update => "ms-settings:windowsupdate",
        WindowsPage.Drivers => "ms-settings:windowsupdate-optionalupdates",
        WindowsPage.Power => "ms-settings:powersleep",
        WindowsPage.Security => "ms-settings:windowsdefender",
        WindowsPage.Drives => "ms-settings:disksandvolumes",
        WindowsPage.Applications => "ms-settings:appsfeatures",
        WindowsPage.Encryption => "ms-settings:deviceencryption",
        WindowsPage.RemoteDesktop => "ms-settings:remotedesktop",
        WindowsPage.AccountControl => Path.Combine(Environment.SystemDirectory, "UserAccountControlSettings.exe"),
        _ => throw new ArgumentOutOfRangeException(nameof(page)),
    };
}
