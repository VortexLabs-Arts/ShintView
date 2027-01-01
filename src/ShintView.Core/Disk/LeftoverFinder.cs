using ShintView.Core.Programs;
using ShintView.Core.Services;

namespace ShintView.Core.Disk;

public enum LeftoverLink
{
    InstallFolder,
    SameName,
    SameNameInPublisher,
}

/// <param name="MayHoldFiles">Saved games, documents, pictures or videos may be inside.</param>
public sealed record Leftover(string Path, long Size, LeftoverLink Link, bool MayHoldFiles);

/// <summary>
/// Finds the folders that an uninstalled application surely left. Only an exact name counts, and any doubt leaves the folder out.
/// </summary>
public static class LeftoverFinder
{
    private const int ShortestName = 3;
    private const string SavedGames = "LocalLow";

    private static readonly string[] CompanyWords =
        ["inc", "llc", "ltd", "limited", "gmbh", "corp", "corporation", "company", "co", "ab", "ag", "bv", "sa", "sas", "sarl", "srl", "sro", "foundation", "the"];

    private static readonly string[] TooCommon =
    [
        "app", "apps", "application", "backup", "cache", "client", "common", "config", "data", "default", "desktop", "games", "launcher", "local", "logs",
        "manager", "programs", "public", "roaming", "service", "settings", "setup", "shared", "studio", "suite", "temp", "tools", "update", "updater", "user", "users",
    ];

    private static readonly string[] SaveWords = ["save", "sauvegarde", "backup", "profile", "world"];

    private static readonly EnumerationOptions Everything = new() { AttributesToSkip = 0, IgnoreInaccessible = false };

    /// <param name="others">The names of all that is still installed.</param>
    /// <param name="roots">The folders where applications keep their settings.</param>
    /// <param name="canGo">The last word of the protections: a folder they refuse is left out.</param>
    public static IReadOnlyList<Leftover> Find(
        FoundItem application, IReadOnlyCollection<string> others, IEnumerable<string> roots, Func<string, bool> canGo)
    {
        if (ApplicationVersions.IsMadeToStayTogether(application))
        {
            return [];
        }

        var keptNames = others.Select(KeyOf).ToArray();
        string[] publishers = [.. new[] { KeyOf(application.Publisher ?? ""), KeyOf(WithoutCompanyWords(application.Publisher ?? "")) }.Where(key => key.Length > 0).Distinct()];
        var names = new[] { application.Name, ApplicationVersions.NameWithoutVersion(application) }.Select(KeyOf).Where(IsClear).ToHashSet();
        var shortNames = names.Concat(publishers
            .SelectMany(publisher => names.Where(name => name.StartsWith(publisher, StringComparison.Ordinal)).Select(name => name[publisher.Length..]))
            .Where(IsClear)).ToHashSet();

        var found = new Dictionary<string, LeftoverLink>(StringComparer.OrdinalIgnoreCase);
        if (application.InstallFolder is { } installed && Directory.Exists(installed) && names.Contains(KeyOf(Path.GetFileName(installed))))
        {
            found[installed] = LeftoverLink.InstallFolder;
        }

        foreach (var folder in roots.SelectMany(FoldersIn))
        {
            var key = KeyOf(Path.GetFileName(folder));
            if (names.Contains(key))
            {
                found.TryAdd(folder, LeftoverLink.SameName);
            }
            else if (publishers.Contains(key) && !IsLink(new DirectoryInfo(folder)))
            {
                foreach (var inside in FoldersIn(folder).Where(inside => shortNames.Contains(KeyOf(Path.GetFileName(inside)))))
                {
                    found.TryAdd(inside, LeftoverLink.SameNameInPublisher);
                }
            }
        }

        return
        [
            .. found.Where(one => !IsUsedByAnother(one.Key) && !KnownFolders.IsShared(one.Key) && canGo(one.Key))
                .Select(one => Measure(one.Key, one.Value)).OfType<Leftover>()
                .OrderByDescending(leftover => leftover.Size),
        ];

        bool IsUsedByAnother(string folder) => keptNames.Any(name => name.Contains(KeyOf(Path.GetFileName(folder)), StringComparison.Ordinal));
    }

    private static bool IsClear(string key) => key.Length >= ShortestName && !TooCommon.Contains(key) && key.Any(char.IsLetter);

    private static string KeyOf(string name) =>
        string.Concat(name.Where(letter => char.IsLetterOrDigit(letter) || letter is '+' or '#')).ToLowerInvariant();

    private static string WithoutCompanyWords(string publisher) => string.Join(
        ' ', publisher.Split([' ', ',', '(', ')'], StringSplitOptions.RemoveEmptyEntries).Where(word => !CompanyWords.Contains(KeyOf(word))));

    private static string[] FoldersIn(string folder)
    {
        try
        {
            return Directory.GetDirectories(folder);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static bool IsLink(FileSystemInfo item) => item.Attributes.HasFlag(FileAttributes.ReparsePoint) && item.LinkTarget is not null;

    // A folder that holds a link, or that cannot be read whole, is a doubt.
    private static Leftover? Measure(string folder, LeftoverLink link)
    {
        long size = 0;
        var mayHoldFiles = folder.Split(Path.DirectorySeparatorChar).Contains(SavedGames, StringComparer.OrdinalIgnoreCase);
        var waiting = new Stack<DirectoryInfo>([new DirectoryInfo(folder)]);
        try
        {
            while (waiting.TryPop(out var next))
            {
                if (IsLink(next))
                {
                    return null;
                }

                foreach (var item in next.EnumerateFileSystemInfos("*", Everything))
                {
                    mayHoldFiles = mayHoldFiles || MayHoldFiles(item);
                    if (item is DirectoryInfo inside)
                    {
                        waiting.Push(inside);
                    }
                    else if (item is FileInfo file)
                    {
                        if (IsLink(file))
                        {
                            return null;
                        }

                        size += file.Length;
                    }
                }
            }

            return new Leftover(folder, size, link, mayHoldFiles);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static bool MayHoldFiles(FileSystemInfo item) =>
        SaveWords.Any(word => item.Name.Contains(word, StringComparison.OrdinalIgnoreCase))
        || (item is FileInfo && FileClassifier.IsPersonal(item.Name));
}
