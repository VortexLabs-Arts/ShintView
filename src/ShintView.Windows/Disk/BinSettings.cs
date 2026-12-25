using System.Runtime.Versioning;
using Microsoft.Win32;
using Windows.Win32;

namespace ShintView.Windows.Disk;

[SupportedOSPlatform("windows10.0.17763")]
internal sealed record BinSettings(bool IsOn, long Capacity)
{
    private const string Volumes = @"Software\Microsoft\Windows\CurrentVersion\Explorer\BitBucket\Volume";
    private const string Policies = @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer";
    private const string VolumePrefix = @"\\?\Volume";
    private const int UsualPart = 20;

    public static BinSettings Of(string root)
    {
        using var settings = Registry.CurrentUser.OpenSubKey($@"{Volumes}\{IdOf(root)}");
        var isOn = settings?.GetValue("NukeOnDelete") is not (int and not 0) && !IsForbidden(Registry.CurrentUser) && !IsForbidden(Registry.LocalMachine);
        return new BinSettings(
            isOn,
            settings?.GetValue("MaxCapacity") is int megabytes ? (uint)megabytes * 1048576L : new DriveInfo(root).TotalSize / UsualPart);
    }

    private static bool IsForbidden(RegistryKey place)
    {
        using var policies = place.OpenSubKey(Policies);
        return policies?.GetValue("NoRecycleFiles") is int and not 0;
    }

    private static string IdOf(string root)
    {
        Span<char> name = stackalloc char[64];
        return PInvoke.GetVolumeNameForVolumeMountPoint(root, name)
            ? new string(name[..name.IndexOf('\0')])[VolumePrefix.Length..].TrimEnd('\\')
            : throw new IOException($"{root} has no volume.");
    }
}
