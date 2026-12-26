using System.ComponentModel;
using ShintView.Core.Hardware;
using Windows.Win32;
using Windows.Win32.Devices.Display;
using Windows.Win32.Foundation;

namespace ShintView.Windows.Hardware;

internal static class Screens
{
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
        var rate = path.targetInfo.refreshRate;
        var screen = new PcScreen
        {
            Name = NameOf(path.targetInfo),
            Hertz = rate.Denominator == 0 || rate.Numerator == 0 ? null : (double)rate.Numerator / rate.Denominator,
        };
        return mode < modes.Length && modes[mode].infoType == DISPLAYCONFIG_MODE_INFO_TYPE.DISPLAYCONFIG_MODE_INFO_TYPE_SOURCE
            ? screen with { Width = (int)modes[mode].Anonymous.sourceMode.width, Height = (int)modes[mode].Anonymous.sourceMode.height }
            : screen;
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
        return PInvoke.DisplayConfigGetDeviceInfo(ref name.header) == 0 ? MakerText.Clean(name.monitorFriendlyDeviceName.ToString()) : null;
    }

    private static void Check(WIN32_ERROR error)
    {
        if (error != WIN32_ERROR.ERROR_SUCCESS)
        {
            throw new Win32Exception((int)error);
        }
    }
}
