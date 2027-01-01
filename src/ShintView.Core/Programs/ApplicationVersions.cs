using System.Text.RegularExpressions;
using ShintView.Core.Disk;
using ShintView.Core.Services;

namespace ShintView.Core.Programs;

public static partial class ApplicationVersions
{
    // These are made to stay side by side: each program asks for its own version.
    private static readonly string[] MadeToStayTogether =
    [
        "Visual C++", ".NET", "Redistributable", "Runtime", "SDK", "Framework", "Targeting Pack", "Toolset", "Driver", "Pilote",
        "Java", "JDK", "JRE", "OpenJDK", "Python", "Node.js", "DirectX", "Vulkan", "OpenAL", "PhysX", "WebView2",
    ];

    public static IReadOnlyList<FoundItem> OthersOf(FoundItem application, IReadOnlyList<FoundItem> all) =>
        Groups(all).FirstOrDefault(group => group.Any(item => item.ApplicationId == application.ApplicationId)) is { } versions
            ? [.. versions.Where(item => item.ApplicationId != application.ApplicationId)]
            : [];

    public static IReadOnlyList<IReadOnlyList<FoundItem>> Groups(IReadOnlyList<FoundItem> all) =>
    [
        .. all.Where(item => item is { Version: not null, InstallFolder: not null, Publisher: not null }
                && !IsMadeToStayTogether(item))
            .GroupBy(item => (NameWithoutVersion(item).ToUpperInvariant(), item.Publisher!.ToUpperInvariant()))
            .Select(InDifferentFolders)
            .Where(group => group.Count > 1),
    ];

    public static bool IsMadeToStayTogether(FoundItem item) =>
        MadeToStayTogether.Any(name => item.Name.Contains(name, StringComparison.OrdinalIgnoreCase));

    public static FoundItem? OwnerOf(string path, IReadOnlyList<FoundItem> all) => all
        .Where(item => item.InstallFolder is { } folder && !KnownFolders.IsShared(folder) && FolderPath.IsSameOrInside(path, folder))
        .MaxBy(item => item.InstallFolder!.Length);

    private static List<FoundItem> InDifferentFolders(IEnumerable<FoundItem> items)
    {
        var kept = new List<FoundItem>();
        foreach (var item in items.OrderBy(item => item.InstallFolder!.Length))
        {
            if (!kept.Any(other => FolderPath.IsSameOrInside(item.InstallFolder!, other.InstallFolder!)))
            {
                kept.Add(item);
            }
        }

        return kept;
    }

    // "App 4.5 (x64 fr)" and "App 4.2" are the same application. "Game 2" and "Game 3" are not.
    public static string NameWithoutVersion(FoundItem item)
    {
        var name = Kind().Replace(item.Name, " ");
        name = Number().Replace(name, number => IsVersion(number.Groups["number"].Value, item.Version ?? "") ? " " : number.Value);
        return Spaces().Replace(name, " ").Trim(' ', '-');
    }

    private static bool IsVersion(string number, string version) => version == number || version.StartsWith($"{number}.", StringComparison.Ordinal);

    [GeneratedRegex(@"\((?:\s*(?:x64|x86|x32|arm64|amd64|win64|win32|(?:32|64)[- ]bits?|[a-z]{2}(?:-[a-z]{2})?|user|system)\s*)+\)|\b(?:x64|x86|arm64|amd64|(?:32|64)[- ]bits?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Kind();

    [GeneratedRegex(@"\b(?:version\s+|v)?(?<number>\d+(?:\.\d+)+)", RegexOptions.IgnoreCase)]
    private static partial Regex Number();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
