using System.Diagnostics;
using System.Globalization;
using System.Management;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using ShintView.Core.Hardware;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.TpmBaseServices;
using Windows.Win32.UI.Shell;

namespace ShintView.Windows.Hardware;

/// <summary>Reads the security settings that Windows shows without administrator rights. What cannot be read stays unknown.</summary>
internal static class SecurityReader
{
    private const string Machine = @"HKEY_LOCAL_MACHINE\";
    private const string Accounts = Machine + @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System";
    private const string RefusesRemoteDesktop = "fDenyTSConnections";

    public static SecurityPart Read() => new()
    {
        StartsSafely = Try(() => SecuritySettings.IsOn(Number(Machine + @"SYSTEM\CurrentControlSet\Control\SecureBoot\State", "UEFISecureBootEnabled"))),
        AsksBeforeChanges = Try(() => SecuritySettings.AsksBeforeChanges(Number(Accounts, "EnableLUA"), Number(Accounts, "ConsentPromptBehaviorAdmin"))),
        AcceptsRemoteDesktop = Try(() => SecuritySettings.AcceptsRemoteDesktop(
            Number(Machine + @"SOFTWARE\Policies\Microsoft\Windows NT\Terminal Services", RefusesRemoteDesktop),
            Number(Machine + @"SYSTEM\CurrentControlSet\Control\Terminal Server", RefusesRemoteDesktop))),
        Chip = Try(ReadChip),
        IsEncrypted = Try(() => SecuritySettings.IsEncrypted(ReadEncryption(Path.GetPathRoot(Environment.SystemDirectory)!))),
        ProtectsMemory = Try(() => SecuritySettings.ProtectsMemory(ReadRunningServices())),
    };

    public static unsafe int ReadEncryption(string root)
    {
        PInvoke.PSGetPropertyKeyFromName("System.Volume.BitLockerProtection", out var property).ThrowOnFailure();
        var kind = typeof(IShellItem2).GUID;
        object found;
        fixed (char* path = root)
        {
            PInvoke.SHCreateItemFromParsingName(path, null, &kind, out found).ThrowOnFailure();
        }

        ((IShellItem2)found).GetInt32(&property, out var protection);
        return protection;
    }

    private static SecurityChip? ReadChip()
    {
        const uint AnyVersion2Structure = 1;
        var chip = new TPM_DEVICE_INFO { structVersion = AnyVersion2Structure };
        var answer = (HRESULT)(int)PInvoke.Tbsi_GetDeviceInfo(MemoryMarshal.AsBytes(new Span<TPM_DEVICE_INFO>(ref chip)));
        return answer == HRESULT.TBS_E_TPM_NOT_FOUND ? SecurityChip.Missing
            : answer.Succeeded ? SecuritySettings.ChipOf(chip.tpmVersion)
            : null;
    }

    private static int[]? ReadRunningServices()
    {
        using var search = new ManagementObjectSearcher(@"root\Microsoft\Windows\DeviceGuard", "SELECT SecurityServicesRunning FROM Win32_DeviceGuard");
        using var found = search.Get();
        foreach (var guard in found)
        {
            using (guard)
            {
                return (guard["SecurityServicesRunning"] as uint[])?.Select(service => (int)service).ToArray();
            }
        }

        return null;
    }

    private static int? Number(string key, string name) => Registry.GetValue(key, name, null) as int?;

    private static T? Try<T>(Func<T?> read)
        where T : struct
    {
        try
        {
            return read();
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            Trace.TraceWarning("A security setting cannot be read: {0}", error.Message);
            return null;
        }
    }
}
