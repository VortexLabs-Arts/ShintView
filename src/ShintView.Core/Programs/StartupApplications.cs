using System.Globalization;
using System.Text;
using ShintView.Core.Disk;

namespace ShintView.Core.Programs;

public sealed record StartupApplication(string Shortcut, string Name, string ProgramId, string? Publisher)
{
    public string Name { get; init; } = PlainName.Of(Name);

    public string Arguments { get; init; } = "";

    public bool NeedsAdministrator { get; init; }
}

public static class StartupApplications
{
    private const string ShintView = "ShintView.exe";

    private static readonly string[] WindowsFolders =
        ["Internet Explorer", "Windows Defender", "Windows Mail", "Windows Media Player", "Windows NT", "Windows Photo Viewer"];

    private static readonly string[] UninstallerSigns = ["uninst", "unins0", "desinst", "deinst", "disinst"];
    private static readonly string[] HelpWords = ["help", "aide", "hilfe", "ayuda", "manual", "manuel", "readme", "documentation", "faq"];
    private static readonly string[] SiteSigns = ["://", "--app=", "--app-id="];

    public static IReadOnlyList<StartupApplication> Offer(
        IEnumerable<StartupApplication> found, IReadOnlyList<StartupEntry> entries, string windowsFolder)
    {
        var offered = new List<StartupApplication>();
        foreach (var application in found
            .Where(application => !IsPartOfWindows(application.ProgramId, windowsFolder)
                && !IsSame(FileOf(application), ShintView)
                && !IsUninstaller(application)
                && !IsHelp(application.Name)
                && !SiteSigns.Any(sign => application.Arguments.Contains(sign, StringComparison.OrdinalIgnoreCase))
                && !entries.Any(entry => IsSame(entry.ProgramId, application.ProgramId) || IsSame(entry.Name, application.Name)))
            .OrderBy(application => application.Arguments.Length > 0)
            .ThenBy(application => application.Name.Length)
            .ThenBy(application => application.Shortcut, StringComparer.OrdinalIgnoreCase))
        {
            if (!offered.Any(other => IsCopy(application, other)))
            {
                offered.Add(application);
            }
        }

        return [.. offered.OrderBy(application => application.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    // Two tools can share one engine, such as Java: only their arguments tell them apart.
    private static bool IsCopy(StartupApplication application, StartupApplication other) =>
        (IsSame(application.ProgramId, other.ProgramId) && (other.Arguments.Length == 0 || other.Arguments == application.Arguments))
        || (IsSame(application.Name, other.Name) && application.Publisher == other.Publisher);

    private static bool IsPartOfWindows(string program, string windowsFolder) =>
        FolderPath.IsSameOrInside(program, windowsFolder)
        || program.Split('\\').Any(part => WindowsFolders.Contains(part, StringComparer.OrdinalIgnoreCase));

    private static bool IsUninstaller(StartupApplication application)
    {
        var text = WithoutAccents($"{application.Name} {FileOf(application)} {application.Arguments}");
        return UninstallerSigns.Any(sign => text.Contains(sign, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsHelp(string name) =>
        name.Split(' ', '-', '_', '.', '(', ')').Any(word => HelpWords.Contains(word, StringComparer.OrdinalIgnoreCase));

    private static string WithoutAccents(string text) => string.Concat(
        text.Normalize(NormalizationForm.FormD).Where(letter => CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark));

    private static string FileOf(StartupApplication application) => application.ProgramId[(application.ProgramId.LastIndexOf('\\') + 1)..];

    private static bool IsSame(string? one, string? other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);
}
