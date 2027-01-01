namespace ShintView.Windows.Programs;

internal static class StartupCommand
{
    private const string Updater = "Update.exe";
    private const string UpdaterArgument = "--processStart";

    private static readonly HashSet<string> Launchers = new(StringComparer.OrdinalIgnoreCase)
    {
        "cmd.exe", "conhost.exe", "cscript.exe", "explorer.exe", "msiexec.exe", "mshta.exe", "powershell.exe", "pwsh.exe",
        "regsvr32.exe", "rundll32.exe", "wscript.exe",
    };

    public static ProgramFile? ProgramOf(string command) => InstalledPrograms.Split(command) is var (file, arguments)
        ? ProgramOf(file, arguments)
        : null;

    public static ProgramFile? ProgramOf(string file, string arguments)
    {
        file = Path.IsPathFullyQualified(file) ? file : FindInWindows(file) ?? file;
        if (!File.Exists(file) || Launchers.Contains(Path.GetFileName(file)))
        {
            return null;
        }

        return ProgramFile.Read(BehindUpdater(file, arguments) ?? file);
    }

    private static string? FindInWindows(string name) => new[] { Environment.SystemDirectory, Environment.GetFolderPath(Environment.SpecialFolder.Windows) }
        .Select(folder => Path.Combine(folder, name))
        .FirstOrDefault(File.Exists);

    // Discord and many others start through their updater, which would hide their real name.
    private static string? BehindUpdater(string file, string arguments)
    {
        if (!Path.GetFileName(file).Equals(Updater, StringComparison.OrdinalIgnoreCase)
            || arguments.IndexOf(UpdaterArgument, StringComparison.OrdinalIgnoreCase) is not (>= 0 and var start))
        {
            return null;
        }

        var name = arguments[(start + UpdaterArgument.Length)..].Trim(' ', '=', '"').Split('"')[0].Split(" --")[0].Trim();
        return Path.GetFileName(name) != name || name.Length == 0
            ? null
            : new DirectoryInfo(Path.GetDirectoryName(file)!).GetDirectories("app-*")
                .OrderByDescending(folder => folder.LastWriteTimeUtc)
                .Select(folder => Path.Combine(folder.FullName, name))
                .FirstOrDefault(File.Exists);
    }
}
