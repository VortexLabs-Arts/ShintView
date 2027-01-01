using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;
using System.Security;
using Microsoft.Win32;
using ShintView.Core.Disk;
using ShintView.Core.Past;
using ShintView.Core.Programs;
using ShintView.Core.Services;
using ShintView.Windows.Disk;
using Windows.Win32;

namespace ShintView.Windows.Programs;

[SupportedOSPlatform("windows10.0.17763")]
public static class InstalledPrograms
{
    private const string Key = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
    private const string StorePackages = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages";
    private const int Refused = 1223;
    private static readonly string[] Extensions = [".exe", ".cmd", ".bat"];

    private static readonly ConcurrentDictionary<string, Process> Uninstallers = new();

    private static readonly (string Name, RegistryHive Hive, RegistryView View)[] Lists =
    [
        ("all", RegistryHive.LocalMachine, RegistryView.Registry64),
        ("all32", RegistryHive.LocalMachine, RegistryView.Registry32),
        ("me", RegistryHive.CurrentUser, RegistryView.Default),
    ];

    public static IEnumerable<ApplicationPlace> Places => Read().Select(PlaceOf).OfType<ApplicationPlace>();

    public static IReadOnlyList<string> Folders => [.. Read().Select(program => program.Folder).Where(folder => folder.Length > 0)];

    public static IReadOnlySet<string> Ids => Read().Select(program => program.Id).ToHashSet();

    public static IReadOnlyList<InstalledItem> Inventory() =>
    [
        .. Read(mustBeComplete: true).Select(program => new InstalledItem(
            program.Name, program.Version, program.Installed is { } date ? DateOnly.FromDateTime(date) : null)).Distinct(),
    ];

    /// <summary>All that is still installed, with the parts that Windows hides and the applications of the Microsoft Store.</summary>
    public static IReadOnlyCollection<string> EveryName()
    {
        using var store = Registry.CurrentUser.OpenSubKey(StorePackages);
        return
        [
            .. Read(mustBeComplete: true, withHidden: true).Select(program => program.Name),
            .. store?.GetSubKeyNames().Select(name => name.Split('_')[0]) ?? [],
        ];
    }

    public static IReadOnlyList<FoundItem> All() => InOrder(Distinct(Read()).Select(program => Describe(null, program, isAlone: false)));

    public static IReadOnlyList<FoundItem> On(DiskTree tree)
    {
        var root = tree.Name(DiskTree.Root);
        var isSystemDrive = Environment.SystemDirectory.StartsWith(root, StringComparison.OrdinalIgnoreCase);
        var all = Distinct(Read())
            .Select(program => (Program: program, Paths: RecycleGuard.BothPaths(program.Folder).ToArray()))
            .ToArray();
        var personal = RecycleGuard.PersonalFolders;
        return InOrder(all
            .Where(one => one.Program.Folder.Length > 0 ? one.Program.Folder.StartsWith(root, StringComparison.OrdinalIgnoreCase) : isSystemDrive)
            .Select(one => Describe(tree, one.Program, isAlone: !all.Where(other => other.Program != one.Program)
                .SelectMany(other => other.Paths)
                .Concat(personal)
                .Any(path => one.Paths.Any(folder => FolderPath.IsSameOrInside(path, folder))))));
    }

    public static UninstallResult Uninstall(string id)
    {
        if (Read().FirstOrDefault(program => program.Id == id) is not { } found || Split(found.Command) is not var (file, arguments))
        {
            return UninstallResult.Failed;
        }

        if (Uninstallers.TryRemove(id, out var last))
        {
            if (IsOpen(last))
            {
                Uninstallers[id] = last;
                return UninstallResult.AlreadyOpen;
            }

            last.Dispose();
        }

        try
        {
            // Steam and others uninstall from their own window, then stay open: nothing tells when they are done.
            if (Process.Start(new ProcessStartInfo(file, arguments) { UseShellExecute = true }) is { } process
                && !arguments.Contains("://", StringComparison.Ordinal))
            {
                Uninstallers[id] = process;
            }

            return UninstallResult.Opened;
        }
        catch (Win32Exception error)
        {
            return error.NativeErrorCode == Refused ? UninstallResult.Cancelled : UninstallResult.Failed;
        }
    }

    public static (string File, string Arguments)? Split(string command)
    {
        command = Environment.ExpandEnvironmentVariables(command.Trim());
        if (command.StartsWith('"'))
        {
            var end = command.IndexOf('"', 1);
            return end > 1 ? (command[1..end], command[(end + 1)..].Trim()) : null;
        }

        for (var end = NextProgram(0); end >= 0; end = NextProgram(end + 1))
        {
            var file = command[..(end + 4)];
            if (file.Equals("MsiExec.exe", StringComparison.OrdinalIgnoreCase))
            {
                return (Path.Combine(Environment.SystemDirectory, file), command[(end + 4)..].Trim().Replace("/I{", "/X{", StringComparison.OrdinalIgnoreCase));
            }

            file = Path.GetFileName(file) == file ? Path.Combine(Environment.SystemDirectory, file) : file;
            if (File.Exists(file))
            {
                return (file, command[(end + 4)..].Trim());
            }
        }

        return null;

        int NextProgram(int start) => Extensions.Select(extension => command.IndexOf(extension, start, StringComparison.OrdinalIgnoreCase))
            .Where(place => place >= 0).DefaultIfEmpty(-1).Min();
    }

    // Many uninstallers start another program, then close. Keeping the first one open here also keeps its number from being reused.
    private static bool IsOpen(Process uninstaller) =>
        !uninstaller.HasExited || ProcessList.Read().Any(process => process.ParentId == uninstaller.Id);

    // Many applications never say where they are. Their program and their uninstaller then tell it, when they are together.
    private static ApplicationPlace? PlaceOf(Program program)
    {
        var icon = program.Icon.LastIndexOf(',') is var comma and > 0 ? program.Icon[..comma] : program.Icon;
        string[] files = [.. new[] { icon, Split(program.Command)?.File ?? "" }.Where(Path.IsPathFullyQualified).Select(Path.GetFullPath)];
        if (program.Folder.Length > 0)
        {
            return new ApplicationPlace(program.Folder, program.Name, files.Any(file => FolderPath.IsSameOrInside(file, program.Folder)));
        }

        return files is [var one, var other]
            && !one.Equals(other, StringComparison.OrdinalIgnoreCase)
            && Path.GetDirectoryName(one) is { } folder
            && folder.Equals(Path.GetDirectoryName(other), StringComparison.OrdinalIgnoreCase)
            ? new ApplicationPlace(folder, program.Name, IsProven: true)
            : null;
    }

    private static IEnumerable<Program> Distinct(IEnumerable<Program> programs) =>
        programs.DistinctBy(program => (program.Name, program.Version, program.Folder.ToUpperInvariant()));

    private static FoundItem[] InOrder(IEnumerable<FoundItem> items) =>
        [.. items.OrderByDescending(item => item.Size).ThenBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)];

    private static FoundItem Describe(DiskTree? tree, Program program, bool isAlone)
    {
        var node = program.Folder.Length > 0 ? tree?.Find(program.Folder) : null;
        var measured = isAlone && node is { } own ? tree!.Size(own) : 0;
        return new FoundItem(
            program.Name,
            program.Folder.Length > 0 ? program.Folder : program.Publisher,
            measured > 0 ? measured : program.Size,
            program.Installed,
            node is { } folder ? tree!.Category(folder) : FileCategory.Applications)
        {
            ApplicationId = program.Id,
            Publisher = program.Publisher.Length > 0 ? program.Publisher : null,
            Version = program.Version.Length > 0 ? program.Version : null,
            Icon = program.Icon.Length > 0 ? program.Icon : null,
            IsEstimated = measured == 0 && program.Size > 0,
        };
    }

    private static List<Program> Read(bool mustBeComplete = false, bool withHidden = false)
    {
        var programs = new List<Program>();
        foreach (var (name, hive, view) in Lists)
        {
            using var root = RegistryKey.OpenBaseKey(hive, view);
            using var all = root.OpenSubKey(Key);
            foreach (var child in all?.GetSubKeyNames() ?? [])
            {
                try
                {
                    using var key = all!.OpenSubKey(child);
                    if (key is not null && Read(key, $"{name}\\{child}", child, withHidden) is { } program)
                    {
                        programs.Add(program);
                    }
                }
                catch (Exception error) when (!mustBeComplete && error is (SecurityException or UnauthorizedAccessException or IOException))
                {
                    Trace.TraceWarning("The program {0} was not read: {1}", child, error.Message);
                }
            }
        }

        return programs;
    }

    private static Program? Read(RegistryKey key, string id, string code, bool withHidden)
    {
        var name = TextOf("DisplayName");
        var command = TextOf("UninstallString");
        if (name.Length == 0
            || (!withHidden && (command.Length == 0 || key.GetValue("SystemComponent") is 1 || TextOf("ParentKeyName").Length > 0)))
        {
            return null;
        }

        var folder = TextOf("InstallLocation").Trim('"').TrimEnd('\\', '/');
        return new Program(
            id,
            PlainName.Of(name),
            Path.IsPathFullyQualified(folder) && folder.Length > 3 ? Path.GetFullPath(folder) : "",
            TextOf("Publisher"),
            TextOf("DisplayVersion"),
            TextOf("DisplayIcon") is { Length: > 0 } icon ? OnThisPc(icon) : IconOf(code),
            key.GetValue("EstimatedSize") is int kilobytes ? (uint)kilobytes * 1024L : 0,
            DateTime.TryParseExact(
                TextOf("InstallDate"), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var date) ? date : null,
            command);

        string TextOf(string value) => (key.GetValue(value) as string)?.Trim() ?? "";
    }

    // An icon kept on another PC of the network would make the list wait.
    private static string OnThisPc(string icon)
    {
        icon = Environment.ExpandEnvironmentVariables(icon.Replace("\"", "", StringComparison.Ordinal));
        return icon.StartsWith(@"\\", StringComparison.Ordinal) ? "" : icon;
    }

    // The programs installed by Windows Installer are registered under their code, and it keeps their icon aside.
    private static string IconOf(string code)
    {
        var path = new char[PInvoke.MAX_PATH];
        var length = (uint)path.Length;
        return Guid.TryParse(code, out _) && PInvoke.MsiGetProductInfo(code, "ProductIcon", path, ref length) == 0 ? new string(path, 0, (int)length) : "";
    }

    private sealed record Program(
        string Id, string Name, string Folder, string Publisher, string Version, string Icon, long Size, DateTime? Installed, string Command);
}
