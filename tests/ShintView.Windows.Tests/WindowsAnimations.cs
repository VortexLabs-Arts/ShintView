using System.ComponentModel;
using System.Runtime.InteropServices;

namespace ShintView.Windows.Tests;

/// <summary>Changes the "Animation effects" setting of Windows, and puts it back.</summary>
public sealed partial class WindowsAnimations : IDisposable
{
    private const uint Read = 0x1042;
    private const uint Write = 0x1043;

    private readonly bool _before = AreOn;

    public static bool AreOn
    {
        get
        {
            Check(SystemParametersInfo(Read, 0, out int isOn, 0));
            return isOn != 0;
        }
    }

    public static void Turn(bool on)
    {
        Check(SystemParametersInfo(Write, 0, on ? 1 : 0, 0));
        Assert.Equal(on, AreOn);
    }

    public void Dispose() => Turn(_before);

    private static void Check(bool isDone)
    {
        if (!isDone)
        {
            throw new Win32Exception();
        }
    }

    [LibraryImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SystemParametersInfo(uint action, uint size, out int value, uint change);

    [LibraryImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SystemParametersInfo(uint action, uint size, nint value, uint change);
}
