using Microsoft.Win32;

namespace ShintView.Windows.Programs;

internal static class StartupSwitch
{
    public const string Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved";
    public const string Run = "Run";
    public const string Run32 = "Run32";
    public const string StartupFolder = "StartupFolder";

    private const byte On = 2;
    private const byte OffBit = 1;
    private const int Length = 12;

    // Windows writes nothing until someone changes an entry: without a value, the program starts.
    public static bool IsOn(RegistryKey root, string kind, string name)
    {
        using var key = root.OpenSubKey($@"{Approved}\{kind}");
        return key?.GetValue(name) is not byte[] { Length: > 0 } value || (value[0] & OffBit) == 0;
    }

    public static void Change(string kind, string name, bool isOn)
    {
        using var key = Registry.CurrentUser.CreateSubKey($@"{Approved}\{kind}");
        var value = new byte[Length];
        value[0] = key.GetValue(name) is byte[] { Length: > 0 } previous ? (byte)(previous[0] & ~OffBit) : On;
        if (!isOn)
        {
            value[0] |= OffBit;
            BitConverter.TryWriteBytes(value.AsSpan(4), DateTime.UtcNow.ToFileTimeUtc());
        }

        key.SetValue(name, value, RegistryValueKind.Binary);
    }

    public static void Forget(string kind, string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey($@"{Approved}\{kind}", writable: true);
        key?.DeleteValue(name, throwOnMissingValue: false);
    }
}
