namespace ShintView.Core.Disk;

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

    private static readonly string[] Locked =
    [
        "Windows", "Program Files", "Program Files (x86)", "ProgramData", "$Recycle.Bin",
        "System Volume Information", "Recovery", "Boot", "pagefile.sys", "hiberfil.sys", "swapfile.sys",
    ];

    public static IReadOnlyCollection<string> TextKeys => Keys.Values;

    public static string? TextKeyOf(string path) => Keys.GetValueOrDefault(WithoutDrive(path));

    public static bool IsLocked(string path)
    {
        var relative = WithoutDrive(path);
        if (relative.Length == 0)
        {
            return true;
        }

        var parts = relative.Split('\\', StringSplitOptions.RemoveEmptyEntries);
        var isPersonalFolderItself = parts[0].Equals("Users", StringComparison.OrdinalIgnoreCase) && parts.Length <= 2;
        return isPersonalFolderItself || Locked.Contains(parts[0], StringComparer.OrdinalIgnoreCase);
    }

    private static string WithoutDrive(string path) => path.Length >= 3 && path[1] == ':' ? path[3..] : path;
}
