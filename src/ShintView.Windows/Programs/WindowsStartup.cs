using System.Diagnostics;
using System.Runtime.Versioning;
using Microsoft.Win32;
using ShintView.Core.Programs;
using ShintView.Core.Services;
using ShintView.Windows.Disk;

namespace ShintView.Windows.Programs;

[SupportedOSPlatform("windows10.0.17763")]
public sealed class WindowsStartup(string memory) : IStartupPrograms
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Mine = "me";
    private const string Everyone = "all";
    private const string Store = "store";
    private const string LinkExtension = ".lnk";
    private const string ProgramExtension = ".exe";

    private readonly AddedShortcuts _added = new(memory);

    private static string MyFolder => Environment.GetFolderPath(Environment.SpecialFolder.Startup, Environment.SpecialFolderOption.Create);

    public Task<IReadOnlyList<StartupEntry>> FindAsync() => Task.Run<IReadOnlyList<StartupEntry>>(() => [.. Find()]);

    public Task ChangeAsync(StartupEntry entry, bool isEnabled) => Task.Run(() =>
    {
        if (Find().FirstOrDefault(other => other.Id == entry.Id) is not { IsManagedByWindows: false })
        {
            throw new UnauthorizedAccessException($"{entry.Name} is not an entry that ShintView may change.");
        }

        switch (entry.Id.Split('\\', 3))
        {
            case [Mine, var kind, var name]:
                StartupSwitch.Change(kind, name, isEnabled);
                break;
            case [Store, var family, var task]:
                StoreStartup.Change(family, task, isEnabled);
                break;
        }
    });

    public Task<IReadOnlyList<StartupApplication>> FindApplicationsAsync() => Task.Run(FindApplications);

    public Task AddAsync(StartupApplication application) => Task.Run(() =>
    {
        if (application.NeedsAdministrator || !FindApplications().Contains(application))
        {
            throw new UnauthorizedAccessException($"{application.Name} is not an application that ShintView may add.");
        }

        var shortcut = FreePlaceFor(application.Shortcut);
        StartupSwitch.Forget(StartupSwitch.StartupFolder, Path.GetFileName(shortcut));
        File.Copy(application.Shortcut, shortcut, overwrite: false);
        _added.Add(shortcut);
    });

    public Task<RecycleResult> RemoveAsync(StartupEntry entry) => Task.Run(async () =>
    {
        if (entry.Id.Split('\\') is not [Mine, StartupSwitch.StartupFolder, var name])
        {
            return RecycleResult.Refused;
        }

        var shortcut = Path.Combine(MyFolder, name);
        var answer = RecycleGuard.CheckOurs(shortcut, out var item);
        if (answer == RecycleResult.Done)
        {
            answer = _added.Has(shortcut) ? await RecycleBin.MoveAsync(item) : RecycleResult.Changed;
        }

        if (answer == RecycleResult.Done)
        {
            StartupSwitch.Forget(StartupSwitch.StartupFolder, name);
            _added.Forget(shortcut);
        }

        return answer;
    });

    public void OpenWindowsSettings() => Process.Start(new ProcessStartInfo("ms-settings:startupapps") { UseShellExecute = true })?.Dispose();

    private IReadOnlyList<StartupApplication> FindApplications() => StartupApplications.Offer(
        new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms }
            .Select(place => new DirectoryInfo(Environment.GetFolderPath(place)))
            .Where(menu => menu.Exists)
            .SelectMany(menu => menu.EnumerateFiles($"*{LinkExtension}", new EnumerationOptions { RecurseSubdirectories = true }))
            .Select(ApplicationOf)
            .OfType<StartupApplication>(),
        [.. Find()],
        Environment.GetFolderPath(Environment.SpecialFolder.Windows));

    private static StartupApplication? ApplicationOf(FileInfo shortcut)
    {
        if (Shortcut.Read(shortcut.FullName) is not { } link
            || link.Target.StartsWith(@"\\", StringComparison.Ordinal)
            || StartupCommand.ProgramOf(link.Target, link.Arguments) is not { } program
            || !Path.GetExtension(program.Path).Equals(ProgramExtension, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        try
        {
            return new StartupApplication(shortcut.FullName, Path.GetFileNameWithoutExtension(shortcut.Name), program.Path, program.Company)
            {
                Arguments = link.Arguments,
                NeedsAdministrator = link.AsksForAdministrator || AdministratorRights.AreNeededBy(link.Target) || AdministratorRights.AreNeededBy(program.Path),
            };
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning("The application {0} was not read: {1}", shortcut.Name, error.Message);
            return null;
        }
    }

    private static string FreePlaceFor(string shortcut)
    {
        var name = Path.GetFileNameWithoutExtension(shortcut);
        var place = Path.Combine(MyFolder, name + LinkExtension);
        for (var number = 2; Path.Exists(place); number++)
        {
            place = Path.Combine(MyFolder, $"{name} ({number}){LinkExtension}");
        }

        return place;
    }

    private IEnumerable<StartupEntry> Find()
    {
        using var everyone = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var everyone32 = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
        return
        [
            .. FromRegistry(Registry.CurrentUser, Registry.CurrentUser, Mine, StartupSwitch.Run),
            .. FromRegistry(everyone, everyone, Everyone, StartupSwitch.Run),
            .. FromRegistry(everyone32, everyone, Everyone, StartupSwitch.Run32),
            .. FromFolder(Environment.SpecialFolder.Startup, Registry.CurrentUser, Mine),
            .. FromFolder(Environment.SpecialFolder.CommonStartup, everyone, Everyone),
            .. StoreStartup.Find().Select(Describe),
        ];
    }

    private static IEnumerable<StartupEntry> FromRegistry(RegistryKey root, RegistryKey switches, string owner, string kind)
    {
        using var key = root.OpenSubKey(RunKey);
        foreach (var name in key?.GetValueNames() ?? [])
        {
            if (name.Length > 0 && key!.GetValue(name) is string { Length: > 0 } command)
            {
                yield return Describe($@"{owner}\{kind}\{name}", name, StartupCommand.ProgramOf(command), StartupSwitch.IsOn(switches, kind, name));
            }
        }
    }

    private IEnumerable<StartupEntry> FromFolder(Environment.SpecialFolder place, RegistryKey switches, string owner)
    {
        var folder = new DirectoryInfo(Environment.GetFolderPath(place, Environment.SpecialFolderOption.DoNotVerify));
        foreach (var file in folder.Exists ? folder.GetFiles() : [])
        {
            if ((file.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0)
            {
                continue;
            }

            yield return Describe(
                $@"{owner}\{StartupSwitch.StartupFolder}\{file.Name}",
                Path.GetFileNameWithoutExtension(file.Name) is { Length: > 0 } name ? name : file.Name,
                ProgramOf(file),
                StartupSwitch.IsOn(switches, StartupSwitch.StartupFolder, file.Name)) with
            {
                IsAddedByShintView = owner == Mine && _added.Has(file.FullName),
            };
        }
    }

    private static ProgramFile? ProgramOf(FileInfo file)
    {
        if (!file.Extension.Equals(LinkExtension, StringComparison.OrdinalIgnoreCase))
        {
            return file.Extension.Equals(ProgramExtension, StringComparison.OrdinalIgnoreCase) ? ProgramFile.Read(file.FullName) : null;
        }

        return Shortcut.Read(file.FullName) is { } link ? StartupCommand.ProgramOf(link.Target, link.Arguments) : null;
    }

    private static StartupEntry Describe(string id, string name, ProgramFile? program, bool isOn) =>
        new(id, program is null ? name : program.Description ?? Path.GetFileNameWithoutExtension(program.Path), program?.Company, isOn)
        {
            ProgramId = program?.Path,
            IsManagedByWindows = !id.StartsWith(Mine, StringComparison.Ordinal),
            Caution = program is null ? StartupCaution.None : ProgramLibrary.Shared.CautionOf(program.FileName, program.Company),
        };

    private static StartupEntry Describe(StoreTask task) => new($@"{Store}\{task.Family}\{task.Task}", task.Name, task.Publisher, task.IsOn)
    {
        ProgramId = task.Program,
        IsManagedByWindows = task.State is StoreTaskState.OffByPolicy or StoreTaskState.OnByPolicy,
        Caution = task.Program is { } program ? ProgramLibrary.Shared.CautionOf(Path.GetFileName(program), task.Publisher) : StartupCaution.None,
    };
}
