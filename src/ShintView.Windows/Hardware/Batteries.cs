using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using ShintView.Core.Hardware;
using Windows.Win32;
using Windows.Win32.Devices.DeviceAndDriverInstallation;
using Windows.Win32.Storage.FileSystem;
using Windows.Win32.System.Power;

namespace ShintView.Windows.Hardware;

internal static class Batteries
{
    private const byte NoBattery = 128;
    private const uint OfThePc = 0x80000000;
    private const uint IsForPowerCuts = 0x20000000;
    private const uint HasNoUnit = 0x40000000;
    private const uint Unknown = uint.MaxValue;

    public static BatteryPart Read()
    {
        if (!PInvoke.GetSystemPowerStatus(out var power))
        {
            throw new Win32Exception();
        }

        if (power.BatteryFlag == NoBattery)
        {
            return new BatteryPart { IsPresent = false };
        }

        var batteries = Places().Select(Describe).OfType<BATTERY_INFORMATION>()
            .Where(battery => (battery.Capabilities & (OfThePc | IsForPowerCuts)) == OfThePc)
            .ToArray();
        return batteries.Length > 0 && batteries.All(battery => (battery.Capabilities & HasNoUnit) == 0)
            ? new BatteryPart
            {
                DesignedCapacity = Sum(batteries.Select(battery => battery.DesignedCapacity)),
                FullCapacity = Sum(batteries.Select(battery => battery.FullChargedCapacity)),
            }
            : new BatteryPart();
    }

    private static long? Sum(IEnumerable<uint> capacities) =>
        capacities.All(capacity => capacity is not (0 or Unknown)) ? capacities.Sum(capacity => (long)capacity) : null;

    private static unsafe string[] Places()
    {
        const CM_GET_DEVICE_INTERFACE_LIST_FLAGS Present = CM_GET_DEVICE_INTERFACE_LIST_FLAGS.CM_GET_DEVICE_INTERFACE_LIST_PRESENT;
        if (PInvoke.CM_Get_Device_Interface_List_Size(out var length, PInvoke.GUID_DEVCLASS_BATTERY, null, Present) != CONFIGRET.CR_SUCCESS)
        {
            return [];
        }

        var list = new char[length];
        fixed (char* start = list)
        {
            return PInvoke.CM_Get_Device_Interface_List(PInvoke.GUID_DEVCLASS_BATTERY, null, start, length, Present) == CONFIGRET.CR_SUCCESS
                ? new string(list).Split('\0', StringSplitOptions.RemoveEmptyEntries)
                : [];
        }
    }

    private static BATTERY_INFORMATION? Describe(string place)
    {
        const uint ReadAndWrite = 0xC0000000;
        using var battery = PInvoke.CreateFile(
            place, ReadAndWrite, FILE_SHARE_MODE.FILE_SHARE_READ | FILE_SHARE_MODE.FILE_SHARE_WRITE, null, FILE_CREATION_DISPOSITION.OPEN_EXISTING, 0, null);
        uint wait = 0;
        uint tag = 0;
        if (battery.IsInvalid || !Ask(battery, PInvoke.IOCTL_BATTERY_QUERY_TAG, wait, ref tag) || tag == 0)
        {
            return null;
        }

        var question = new BATTERY_QUERY_INFORMATION { BatteryTag = tag, InformationLevel = BATTERY_QUERY_INFORMATION_LEVEL.BatteryInformation };
        var answer = default(BATTERY_INFORMATION);
        return Ask(battery, PInvoke.IOCTL_BATTERY_QUERY_INFORMATION, question, ref answer) ? answer : null;
    }

    private static unsafe bool Ask<TQuestion, TAnswer>(SafeFileHandle battery, uint code, TQuestion question, ref TAnswer answer)
        where TQuestion : unmanaged
        where TAnswer : unmanaged => PInvoke.DeviceIoControl(
            battery, code, MemoryMarshal.AsBytes(new ReadOnlySpan<TQuestion>(in question)), MemoryMarshal.AsBytes(new Span<TAnswer>(ref answer)), out _, null);
}
