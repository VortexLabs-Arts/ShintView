using System.Globalization;

namespace ShintView.Core.Hardware;

public sealed record WindowsRelease(string Name, DateOnly LastUpdate, bool CanBeExtended);

/// <summary>
/// Last day of the free updates of each version of Windows, read on 1 January 2027 on
/// learn.microsoft.com/windows/release-health and learn.microsoft.com/lifecycle/products.
/// An edition or a version that is not here is unknown, never fine.
/// </summary>
public static class WindowsSupport
{
    private const int LastWindows10 = 19045;

    /// <summary>A PC registered in the program of Microsoft gets updates for Windows 10 22H2 until this day. Windows does not say which PC is registered.</summary>
    public static readonly DateOnly LastExtendedUpdate = new(2027, 10, 12);

    private static readonly HashSet<string> Personal = new(StringComparer.OrdinalIgnoreCase)
    {
        "Core", "CoreN", "CoreSingleLanguage", "CoreCountrySpecific",
        "Professional", "ProfessionalN", "ProfessionalEducation", "ProfessionalEducationN", "ProfessionalWorkstation", "ProfessionalWorkstationN",
    };

    private static readonly HashSet<string> Organization = new(StringComparer.OrdinalIgnoreCase)
    {
        "Enterprise", "EnterpriseN", "Education", "EducationN",
    };

    private static readonly Dictionary<int, (string Name, DateOnly Personal, DateOnly Organization)> Releases = new()
    {
        [17763] = ("Windows 10 1809", new(2020, 11, 10), new(2021, 5, 11)),
        [18362] = ("Windows 10 1903", new(2020, 12, 8), new(2020, 12, 8)),
        [18363] = ("Windows 10 1909", new(2021, 5, 11), new(2022, 5, 10)),
        [19041] = ("Windows 10 2004", new(2021, 12, 14), new(2021, 12, 14)),
        [19042] = ("Windows 10 20H2", new(2022, 5, 10), new(2023, 5, 9)),
        [19043] = ("Windows 10 21H1", new(2022, 12, 13), new(2022, 12, 13)),
        [19044] = ("Windows 10 21H2", new(2023, 6, 13), new(2024, 6, 11)),
        [LastWindows10] = ("Windows 10 22H2", new(2025, 10, 14), new(2025, 10, 14)),
        [22000] = ("Windows 11 21H2", new(2023, 10, 10), new(2024, 10, 8)),
        [22621] = ("Windows 11 22H2", new(2024, 10, 8), new(2025, 10, 14)),
        [22631] = ("Windows 11 23H2", new(2025, 11, 11), new(2026, 11, 10)),
        [26100] = ("Windows 11 24H2", new(2026, 10, 13), new(2027, 10, 12)),
        [26200] = ("Windows 11 25H2", new(2027, 10, 12), new(2028, 10, 10)),
        [26300] = ("Windows 11 26H2", new(2028, 10, 10), new(2029, 10, 9)),
        [28000] = ("Windows 11 26H1", new(2028, 3, 14), new(2029, 3, 13)),
    };

    public static WindowsRelease? Find(WindowsPart? windows)
    {
        if (windows is not { EditionId: { } edition, Build: { } build }
            || !int.TryParse(build.Split('.')[0], NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            || !Releases.TryGetValue(number, out var release))
        {
            return null;
        }

        return Personal.Contains(edition) ? new(release.Name, release.Personal, number == LastWindows10)
            : Organization.Contains(edition) ? new(release.Name, release.Organization, number == LastWindows10)
            : null;
    }
}
