using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Windows.Win32;
using Windows.Win32.Storage.FileSystem;
using Windows.Win32.System.Com;
using Windows.Win32.UI.Shell;

namespace ShintView.Windows.Programs;

internal sealed record ShortcutContent(
    string Target, string Arguments, string Folder, string Description, string Icon, int IconIndex, int Window, int Keys, bool AsksForAdministrator);

[SupportedOSPlatform("windows10.0.17763")]
internal static class Shortcut
{
    private const int LongestText = 1024;

    public static ShortcutContent? Read(string path)
    {
        try
        {
            return Open(path);
        }
        catch (Exception error) when (error is COMException or UnauthorizedAccessException or IOException or ArgumentException)
        {
            return null;
        }
    }

    private static unsafe ShortcutContent? Open(string path)
    {
        var file = new ShellLink();
        try
        {
            fixed (char* name = path)
            {
                ((IPersistFile)file).Load(name, STGM.STGM_READ);
            }

            var link = (IShellLinkW)file;
            var target = new char[LongestText];
            var arguments = new char[LongestText];
            var folder = new char[LongestText];
            var description = new char[LongestText];
            var icon = new char[LongestText];
            WIN32_FIND_DATAW found = default;
            fixed (char* start = target)
            {
                link.GetPath(start, target.Length, &found, (uint)SLGP_FLAGS.SLGP_RAWPATH);
            }

            fixed (char* start = arguments)
            {
                link.GetArguments(start, arguments.Length);
            }

            fixed (char* start = folder)
            {
                link.GetWorkingDirectory(start, folder.Length);
            }

            fixed (char* start = description)
            {
                link.GetDescription(start, description.Length);
            }

            int iconIndex;
            fixed (char* start = icon)
            {
                link.GetIconLocation(start, icon.Length, out iconIndex);
            }

            link.GetShowCmd(out var window);
            link.GetHotkey(out var keys);
            ((IShellLinkDataList)file).GetFlags(out var flags);
            var text = Environment.ExpandEnvironmentVariables(TextOf(target));
            return text.Length == 0 ? null : new ShortcutContent(
                text,
                TextOf(arguments),
                TextOf(folder),
                TextOf(description),
                TextOf(icon),
                iconIndex,
                (int)window,
                keys,
                ((SHELL_LINK_DATA_FLAGS)flags).HasFlag(SHELL_LINK_DATA_FLAGS.SLDF_RUNAS_USER));
        }
        finally
        {
            Marshal.FinalReleaseComObject(file);
        }
    }

    private static string TextOf(char[] buffer) => new(buffer, 0, Math.Max(0, Array.IndexOf(buffer, '\0')));
}
