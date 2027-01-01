using System.ComponentModel;
using ShintView.Core.Hardware;
using Windows.Win32;
using Windows.Win32.Devices.Display;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;

namespace ShintView.Windows.Hardware;

internal static class Screens
{
    private const uint Interlaced = 2;

    public static unsafe IReadOnlyList<PcScreen> Read()
    {
        const QUERY_DISPLAY_CONFIG_FLAGS Active = QUERY_DISPLAY_CONFIG_FLAGS.QDC_ONLY_ACTIVE_PATHS;
        while (true)
        {
            Check(PInvoke.GetDisplayConfigBufferSizes(Active, out var pathCount, out var modeCount));
            var paths = new DISPLAYCONFIG_PATH_INFO[pathCount];
            var modes = new DISPLAYCONFIG_MODE_INFO[modeCount];
            var error = PInvoke.QueryDisplayConfig(Active, ref pathCount, paths, ref modeCount, modes);
            if (error == WIN32_ERROR.ERROR_INSUFFICIENT_BUFFER)
            {
                continue;
            }

            Check(error);
            return [.. paths.Take((int)pathCount).Select(path => Describe(path, modes))];
        }
    }

    private static PcScreen Describe(DISPLAYCONFIG_PATH_INFO path, DISPLAYCONFIG_MODE_INFO[] modes)
    {
        var mode = path.sourceInfo.Anonymous.modeInfoIdx;
        var screen = new PcScreen
        {
            Name = NameOf(path.targetInfo),
            Hertz = HertzOf(path.targetInfo, modes),
            BestHertz = BestHertzOf(path.sourceInfo),
        };
        return mode < modes.Length && modes[mode].infoType == DISPLAYCONFIG_MODE_INFO_TYPE.DISPLAYCONFIG_MODE_INFO_TYPE_SOURCE
            ? screen with { Width = (int)modes[mode].Anonymous.sourceMode.width, Height = (int)modes[mode].Anonymous.sourceMode.height }
            : screen;
    }

    // With a dynamic rate, Windows can give the calm rate for the path and the real one for its mode.
    private static double? HertzOf(DISPLAYCONFIG_PATH_TARGET_INFO target, DISPLAYCONFIG_MODE_INFO[] modes)
    {
        var mode = target.Anonymous.modeInfoIdx;
        var real = mode < modes.Length && modes[mode].infoType == DISPLAYCONFIG_MODE_INFO_TYPE.DISPLAYCONFIG_MODE_INFO_TYPE_TARGET
            ? modes[mode].Anonymous.targetMode.targetVideoSignalInfo.vSyncFreq
            : default;
        return Math.Max(Hertz(target.refreshRate), Hertz(real)) is > 0 and var hertz ? hertz : null;
    }

    private static double Hertz(DISPLAYCONFIG_RATIONAL rate) => rate.Denominator == 0 ? 0 : (double)rate.Numerator / rate.Denominator;

    private static unsafe int? BestHertzOf(DISPLAYCONFIG_PATH_SOURCE_INFO source)
    {
        var place = new DISPLAYCONFIG_SOURCE_DEVICE_NAME
        {
            header =
            {
                type = DISPLAYCONFIG_DEVICE_INFO_TYPE.DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME,
                size = (uint)sizeof(DISPLAYCONFIG_SOURCE_DEVICE_NAME),
                adapterId = source.adapterId,
                id = source.id,
            },
        };
        if (PInvoke.DisplayConfigGetDeviceInfo(ref place.header) != 0)
        {
            return null;
        }

        var name = place.viewGdiDeviceName.ToString();
        return ModeOf(name, ENUM_DISPLAY_SETTINGS_MODE.ENUM_CURRENT_SETTINGS) is { } used ? ScreenMode.BestHertz(used, ModesOf(name)) : null;
    }

    private static IEnumerable<ScreenMode> ModesOf(string screen)
    {
        for (uint index = 0; ModeOf(screen, (ENUM_DISPLAY_SETTINGS_MODE)index) is { } mode; index++)
        {
            yield return mode;
        }
    }

    private static unsafe ScreenMode? ModeOf(string screen, ENUM_DISPLAY_SETTINGS_MODE index)
    {
        var mode = new DEVMODEW { dmSize = (ushort)sizeof(DEVMODEW) };
        return PInvoke.EnumDisplaySettingsEx(screen, index, ref mode, 0)
            ? new ScreenMode(
                (int)mode.dmPelsWidth,
                (int)mode.dmPelsHeight,
                (int)mode.dmBitsPerPel,
                (int)mode.dmDisplayFrequency,
                (mode.Anonymous2.dmDisplayFlags & Interlaced) != 0)
            : null;
    }

    private static unsafe string? NameOf(DISPLAYCONFIG_PATH_TARGET_INFO target)
    {
        var name = new DISPLAYCONFIG_TARGET_DEVICE_NAME
        {
            header =
            {
                type = DISPLAYCONFIG_DEVICE_INFO_TYPE.DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME,
                size = (uint)sizeof(DISPLAYCONFIG_TARGET_DEVICE_NAME),
                adapterId = target.adapterId,
                id = target.id,
            },
        };
        return PInvoke.DisplayConfigGetDeviceInfo(ref name.header) == 0 ? PrivateName.Without(MakerText.Clean(name.monitorFriendlyDeviceName.ToString())) : null;
    }

    private static void Check(WIN32_ERROR error)
    {
        if (error != WIN32_ERROR.ERROR_SUCCESS)
        {
            throw new Win32Exception((int)error);
        }
    }
}
