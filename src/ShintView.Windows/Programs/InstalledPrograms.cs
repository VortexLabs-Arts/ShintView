using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;
using System.Security;
using Microsoft.Win32;
using ShintView.Core.Disk;
using ShintView.Core.Services;

namespace ShintView.Windows.Programs;

[SupportedOSPlatform("windows10.0.17763")]
public static class InstalledPrograms
{
    private const string Key = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
    private const int Refused = 1223;
    private static readonly string[] Extensions = [".exe", ".cmd", ".bat"];

    private static readonly (string Name, RegistryHive Hive, RegistryView View)[] Places =
    [
        ("all", RegistryHive.LocalMachine, RegistryView.Registry64),
        ("all32", RegistryHive.LocalMachine, RegistryView.Registry32),
        ("me", RegistryHive.CurrentUser, RegistryView.Default),
    ];

    public static IReadOnlyList<string> Folders => [.. Read().Select(program => program.Folder).Where(folder => folder.Length > 0)];

    public static IReadOnlySet<string> Ids => Read().Select(program => program.Id).ToHashSet();

    public static IReadOnlyList<FoundItem> On(DiskTree tree)
    {
        var root = tree.Name(DiskTree.Root);
        var isSystemDrive = Environment.SystemDirectory.StartsWith(root, StringComparison.OrdinalIgnoreCase);
        return
        [
            .. Read()
                .Where(program => program.Folder.Length > 0 ? program.Folder.StartsWith(root, StringComparison.OrdinalIgnoreCase) : isSystemDrive)
                .DistinctBy(program => (program.Name, program.Folder))
                .Select(program => Describe(tree, program))
                .OrderByDescending(item => item.Size)
                .ThenBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase),
        ];
    }

    public static UninstallResult Uninstall(string id)
    {
        if (Read().FirstOrDefault(program => program.Id == id) is not { } found || Split(found.Command) is not var (file, arguments))
        {
            return UninstallResult.Failed;
        }

        try
        {
            using var process = Process.Start(new ProcessStartInfo(file, arguments) { UseShellExecute = true });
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

    private static FoundItem Describe(DiskTree tree, Program program)
    {
        var node = program.Folder.Length > 0 ? tree.Find(program.Folder) : null;
        return new FoundItem(
            program.Name,
            program.Folder.Length > 0 ? program.Folder : program.Publisher,
            node is { } measured && tree.Size(measured) > 0 ? tree.Size(measured) : program.Size,
            program.Installed,
            node is { } folder ? tree.Category(folder) : FileCategory.Applications)
        {
            ApplicationId = program.Id,
        };
    }

    private static List<Program> Read()
    {
        var programs = new List<Program>();
        foreach (var (name, hive, view) in Places)
        {
            using var root = RegistryKey.OpenBaseKey(hive, view);
            using var all = root.OpenSubKey(Key);
            foreach (var child in all?.GetSubKeyNames() ?? [])
            {
                try
                {
                    using var key = all!.OpenSubKey(child);
                    if (key is not null && Read(key, $"{name}\\{child}") is { } program)
                    {
                        programs.Add(program);
                    }
                }
                catch (Exception error) when (error is SecurityException or UnauthorizedAccessException or IOException)
                {
                    Trace.TraceWarning("The program {0} was not read: {1}", child, error.Message);
                }
            }
        }

        return programs;
    }

    private static Program? Read(RegistryKey key, string id)
    {
        var name = TextOf("DisplayName");
        var command = TextOf("UninstallString");
        if (name.Length == 0 || command.Length == 0 || key.GetValue("SystemComponent") is 1 || TextOf("ParentKeyName").Length > 0)
        {
            return null;
        }

        var folder = TextOf("InstallLocation").Trim('"').TrimEnd('\\', '/');
        return new Program(
            id,
            name,
            Path.IsPathFullyQualified(folder) && folder.Length > 3 ? Path.GetFullPath(folder) : "",
            TextOf("Publisher"),
            key.GetValue("EstimatedSize") is int kilobytes ? (uint)kilobytes * 1024L : 0,
            DateTime.TryParseExact(
                TextOf("InstallDate"), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var date) ? date : null,
            command);

        string TextOf(string value) => (key.GetValue(value) as string)?.Trim() ?? "";
    }

    private sealed record Program(
        string Id, string Name, string Folder, string Publisher, long Size, DateTime? Installed, string Command);
}
