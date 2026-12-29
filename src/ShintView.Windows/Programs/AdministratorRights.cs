using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;
using ShintView.Core.Programs;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.LibraryLoader;

namespace ShintView.Windows.Programs;

[SupportedOSPlatform("windows10.0.17763")]
internal static unsafe class AdministratorRights
{
    private const string Compatibility = @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers";
    private const string AlwaysAsked = "RUNASADMIN";
    private const int ProgramManifestId = 1;
    private const int ManifestType = 24;

    public static bool AreNeededBy(string program) =>
        ProgramManifest.AsksForAdministrator(ManifestOf(program)) || IsAlwaysAsked(Registry.CurrentUser, program) || IsAlwaysAsked(Registry.LocalMachine, program);

    private static bool IsAlwaysAsked(RegistryKey root, string program)
    {
        using var key = root.OpenSubKey(Compatibility);
        return key?.GetValue(program) is string layers && layers.Contains(AlwaysAsked, StringComparison.OrdinalIgnoreCase);
    }

    private static string ManifestOf(string program)
    {
        using var module = PInvoke.LoadLibraryEx(program, LOAD_LIBRARY_FLAGS.LOAD_LIBRARY_AS_DATAFILE);
        if (module.IsInvalid)
        {
            throw new IOException($"{program} cannot be read.", Marshal.GetHRForLastWin32Error());
        }

        var handle = (HMODULE)module.DangerousGetHandle();
        var found = PInvoke.FindResource(handle, (PCWSTR)(char*)ProgramManifestId, (PCWSTR)(char*)ManifestType);
        if (found.IsNull)
        {
            return "";
        }

        var start = (byte*)PInvoke.LockResource(PInvoke.LoadResource(handle, found));
        using var manifest = new StreamReader(new UnmanagedMemoryStream(start, PInvoke.SizeofResource(handle, found)));
        return manifest.ReadToEnd();
    }
}
