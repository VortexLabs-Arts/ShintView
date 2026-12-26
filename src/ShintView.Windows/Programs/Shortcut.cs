using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Windows.Win32;
using Windows.Win32.Storage.FileSystem;
using Windows.Win32.System.Com;
using Windows.Win32.UI.Shell;

namespace ShintView.Windows.Programs;

[SupportedOSPlatform("windows10.0.17763")]
internal static class Shortcut
{
    private const int LongestText = 1024;

    public static unsafe (string Target, string Arguments)? Read(string path)
    {
        var link = new ShellLink();
        try
        {
            fixed (char* file = path)
            {
                ((IPersistFile)link).Load(file, STGM.STGM_READ);
            }

            var target = new char[LongestText];
            var arguments = new char[LongestText];
            WIN32_FIND_DATAW found = default;
            fixed (char* start = target)
            {
                ((IShellLinkW)link).GetPath(start, target.Length, &found, (uint)SLGP_FLAGS.SLGP_RAWPATH);
            }

            fixed (char* start = arguments)
            {
                ((IShellLinkW)link).GetArguments(start, arguments.Length);
            }

            var text = Environment.ExpandEnvironmentVariables(TextOf(target));
            return text.Length > 0 ? (text, TextOf(arguments)) : null;
        }
        finally
        {
            Marshal.FinalReleaseComObject(link);
        }
    }

    private static string TextOf(char[] buffer) => new(buffer, 0, Math.Max(0, Array.IndexOf(buffer, '\0')));
}
