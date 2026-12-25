using Microsoft.Win32;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace ShintView.Windows.Desktop;

public static class WindowsPreferences
{
    public const string BackgroundArgument = "--background";

    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunName = "ShintView";

    public static unsafe bool WantsAnimations()
    {
        BOOL isOn = true;
        PInvoke.SystemParametersInfo(SYSTEM_PARAMETERS_INFO_ACTION.SPI_GETCLIENTAREAANIMATION, 0, &isOn, default);
        return isOn;
    }

    public static void ForgetEverything(string settingsFolder)
    {
        StartWithWindows(false);
        if (Directory.Exists(settingsFolder))
        {
            Directory.Delete(settingsFolder, recursive: true);
        }
    }

    public static void StartWithWindows(bool isWanted)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        var command = $"\"{Environment.ProcessPath}\" {BackgroundArgument}";
        if (!isWanted)
        {
            key.DeleteValue(RunName, throwOnMissingValue: false);
        }
        else if (key.GetValue(RunName) as string != command)
        {
            key.SetValue(RunName, command);
        }
    }
}
