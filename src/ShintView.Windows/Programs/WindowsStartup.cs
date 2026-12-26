using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;
using ShintView.Core.Programs;
using ShintView.Core.Services;

namespace ShintView.Windows.Programs;

[SupportedOSPlatform("windows10.0.17763")]
public sealed class WindowsStartup : IStartupPrograms
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Mine = "me";
    private const string Everyone = "all";
    private const string Store = "store";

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

    public void OpenWindowsSettings() => Process.Start(new ProcessStartInfo("ms-settings:startupapps") { UseShellExecute = true })?.Dispose();

    private static IEnumerable<StartupEntry> Find()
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

    private static IEnumerable<StartupEntry> FromFolder(Environment.SpecialFolder place, RegistryKey switches, string owner)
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
                StartupSwitch.IsOn(switches, StartupSwitch.StartupFolder, file.Name));
        }
    }

    private static ProgramFile? ProgramOf(FileInfo file)
    {
        if (!file.Extension.Equals(".lnk", StringComparison.OrdinalIgnoreCase))
        {
            return file.Extension.Equals(".exe", StringComparison.OrdinalIgnoreCase) ? ProgramFile.Read(file.FullName) : null;
        }

        try
        {
            return Shortcut.Read(file.FullName) is var (target, arguments) ? StartupCommand.ProgramOf(target, arguments) : null;
        }
        catch (Exception error) when (error is COMException or UnauthorizedAccessException or IOException or ArgumentException)
        {
            return null;
        }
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
