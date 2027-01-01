using Microsoft.Win32;
using ShintView.Core.Past;
using ShintView.Core.Programs;

namespace ShintView.Windows.Programs;

/// <summary>The drivers of the makers. Those of Microsoft come and go with the updates of Windows.</summary>
internal static class InstalledDrivers
{
    private const string Classes = @"SYSTEM\CurrentControlSet\Control\Class";
    private const int NumberLength = 4;

    public static IReadOnlyList<InstalledItem> Read()
    {
        var drivers = new List<InstalledItem>();
        using var classes = Registry.LocalMachine.OpenSubKey(Classes);
        foreach (var kind in classes?.GetSubKeyNames() ?? [])
        {
            using var devices = classes!.OpenSubKey(kind);
            foreach (var number in devices?.GetSubKeyNames() ?? [])
            {
                if (number.Length != NumberLength || !number.All(char.IsAsciiDigit))
                {
                    continue;
                }

                using var device = devices!.OpenSubKey(number);
                if (device?.GetValue("DriverDesc") is string { Length: > 0 } name
                    && device.GetValue("ProviderName") is string { Length: > 0 } maker
                    && !maker.StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase))
                {
                    drivers.Add(new InstalledItem(PlainName.Of(name), device.GetValue("DriverVersion") as string ?? ""));
                }
            }
        }

        return [.. drivers.Distinct()];
    }
}
