using Microsoft.Win32;
using ShintView.Windows.Programs;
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
        ForgetStartup();
        if (Directory.Exists(settingsFolder))
        {
            Directory.Delete(settingsFolder, recursive: true);
        }

        ForgetInstallerLogs(new DirectoryInfo(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "velopack")));
    }

    // Every installer made with Velopack writes in velopack.log, next to one log for each program.
    internal static void ForgetInstallerLogs(DirectoryInfo logs)
    {
        try
        {
            foreach (var log in logs.Exists ? logs.GetFiles("velopack_ShintView*") : [])
            {
                log.Delete();
            }

            if (logs.Exists && logs.EnumerateFileSystemInfos().All(file => file.Name == "velopack.log"))
            {
                logs.Delete(recursive: true);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Trace.TraceWarning("The installer logs stay: {0}", error.Message);
        }
    }

    // Null when Windows does not know ShintView; false when the user turned it off in a list of startup programs.
    public static bool? StartsWithWindows
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(RunName) is null ? null : StartupSwitch.IsOn(Registry.CurrentUser, StartupSwitch.Run, RunName);
        }
    }

    public static void StartWithWindows(bool isWanted)
    {
        if (!isWanted)
        {
            ForgetStartup();
            return;
        }

        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        var command = $"\"{Environment.ProcessPath}\" {BackgroundArgument}";
        if (key.GetValue(RunName) as string != command)
        {
            key.SetValue(RunName, command);
        }

        StartupSwitch.Forget(StartupSwitch.Run, RunName);
    }

    private static void ForgetStartup()
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        key.DeleteValue(RunName, throwOnMissingValue: false);
        StartupSwitch.Forget(StartupSwitch.Run, RunName);
    }
}
