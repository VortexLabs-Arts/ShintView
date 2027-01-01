namespace ShintView.Core.Disk;

public enum DeletionAdvice
{
    Keep,
    WindowsCanClean,
    Check,
}

public static class KnownFolders
{
    private static readonly Dictionary<string, string> Keys = new(StringComparer.OrdinalIgnoreCase)
    {
        [@"Windows"] = "known.windows",
        [@"Windows\WinSxS"] = "known.winsxs",
        [@"Windows\Temp"] = "known.temp",
        [@"Windows\SoftwareDistribution"] = "known.updates",
        [@"Program Files"] = "known.programs",
        [@"Program Files (x86)"] = "known.programs",
        [@"ProgramData"] = "known.programdata",
        [@"Users"] = "known.users",
        [@"$Recycle.Bin"] = "known.recycle",
        [@"System Volume Information"] = "known.restore",
        [@"pagefile.sys"] = "known.pagefile",
        [@"hiberfil.sys"] = "known.hibernation",
        [@"swapfile.sys"] = "known.pagefile",
    };

    private const string Antivirus = "avast! sandbox";

    private static readonly string[] Locked =
    [
        "Windows", "Program Files", "Program Files (x86)", "ProgramData",
        "System Volume Information", "Recovery", "Boot", "pagefile.sys", "hiberfil.sys", "swapfile.sys", Antivirus,
    ];

    private static readonly string[] LockedWithTheirContent =
    [
        @"AppData\Local\Microsoft", @"AppData\Local\Packages", @"AppData\Local\Programs", @"AppData\Roaming\Microsoft",
    ];

    private static readonly string[] LockedInPersonalFolders =
    [
        "Desktop", "Documents", "Downloads", "Music", "Pictures", "Videos",
        "OneDrive", "Saved Games", "Contacts", "Favorites",
        @"AppData", @"AppData\Local", @"AppData\LocalLow", @"AppData\Roaming", .. LockedWithTheirContent,
    ];

    private static readonly string[] SharedByPrograms = [@"Program Files\Common Files", @"Program Files (x86)\Common Files"];

    private static readonly string[] GameStores =
        ["steamapps", "Epic Games", "XboxGames", "WindowsApps", "Riot Games", "GOG Games"];

    private static readonly string[] CleanedByWindows =
        [@"Windows\Temp", @"Windows\SoftwareDistribution\Download", @"Windows.old"];

    private static readonly string[] CleanedByWindowsForEachUser =
        [@"AppData\Local\Temp", @"AppData\Local\Microsoft\Windows\INetCache"];

    public static IReadOnlyCollection<string> TextKeys => Keys.Values;

    public static string? TextKeyOf(string path) => Keys.GetValueOrDefault(WithoutDrive(path));

    public static DeletionAdvice AdviceFor(string path) =>
        IsCleanedByWindows(path) ? DeletionAdvice.WindowsCanClean
        : IsLocked(path) ? DeletionAdvice.Keep
        : DeletionAdvice.Check;

    // Windows cleans the temporary files of its own drive only. Any other place gets no promise.
    private static bool IsCleanedByWindows(string path)
    {
        var relative = WithoutDrive(path);
        if (FolderPath.IsSameOrInside(relative, "$Recycle.Bin"))
        {
            return true;
        }

        return path.StartsWith(@"C:\", StringComparison.OrdinalIgnoreCase)
            && (CleanedByWindows.Any(folder => FolderPath.IsSameOrInside(relative, folder))
                || (relative.Split('\\', 3) is [var users, _, var inside]
                    && users.Equals("Users", StringComparison.OrdinalIgnoreCase)
                    && CleanedByWindowsForEachUser.Any(folder => FolderPath.IsSameOrInside(inside, folder))));
    }

    public static bool IsLocked(string path)
    {
        var relative = WithoutDrive(path);
        if (relative.Length == 0)
        {
            return true;
        }

        var parts = relative.Split('\\', StringSplitOptions.RemoveEmptyEntries);
        return parts[0].StartsWith('$')
            || Locked.Contains(parts[0], StringComparer.OrdinalIgnoreCase)
            || parts.Any(part => GameStores.Contains(part, StringComparer.OrdinalIgnoreCase))
            || (parts[0].Equals("Users", StringComparison.OrdinalIgnoreCase) && IsLockedAmongUsers(parts));
    }

    public static bool IsAntivirus(string path) => FolderPath.IsSameOrInside(WithoutDrive(path), Antivirus);

    // A folder where many things live together never belongs to one application, even when its installer says so.
    public static bool IsShared(string path)
    {
        var relative = WithoutDrive(path).TrimEnd('\\');
        return relative.Split('\\') switch
        {
            [_] => relative.Length == 0 || relative.Equals("Users", StringComparison.OrdinalIgnoreCase) || IsLocked(path),
            [var users, _] when users.Equals("Users", StringComparison.OrdinalIgnoreCase) => true,
            [var users, _, .. var inside] when users.Equals("Users", StringComparison.OrdinalIgnoreCase) =>
                LockedInPersonalFolders.Append(@"AppData\Local\Temp").Contains(string.Join('\\', inside), StringComparer.OrdinalIgnoreCase),
            _ => SharedByPrograms.Contains(relative, StringComparer.OrdinalIgnoreCase),
        };
    }

    private static bool IsLockedAmongUsers(string[] parts)
    {
        if (parts.Length <= 2 || (parts.Length == 3 && parts[2].StartsWith("NTUSER", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        var inside = string.Join('\\', parts[2..]);
        return LockedInPersonalFolders.Contains(inside, StringComparer.OrdinalIgnoreCase)
            || LockedWithTheirContent.Any(folder => inside.StartsWith(folder + '\\', StringComparison.OrdinalIgnoreCase));
    }

    private static string WithoutDrive(string path) => path.Length >= 3 && path[1] == ':' ? path[3..] : path;
}
