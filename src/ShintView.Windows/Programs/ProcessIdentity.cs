using System.Diagnostics;
using ShintView.Core.Measures;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Threading;

namespace ShintView.Windows.Programs;

internal sealed record ProcessIdentity(string? Path, string Name, string Company, ProgramLock Lock)
{
    public bool IsNamedAfterItsFile { get; private init; }

    private static readonly int OwnSession = Process.GetCurrentProcess().SessionId;
    private static readonly string OwnFolder = AppContext.BaseDirectory;
    private static readonly string WindowsFolder = WithSeparator(Environment.GetFolderPath(Environment.SpecialFolder.Windows));

    private static readonly string[] DefenderFolders =
    [
        WithSeparator(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Microsoft", "Windows Defender")),
        WithSeparator(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Windows Defender")),
    ];

    private static readonly HashSet<string> ToolsInWindowsFolder = new(StringComparer.OrdinalIgnoreCase)
    {
        "notepad.exe", "mspaint.exe", "calc.exe", "win32calc.exe", "write.exe", "charmap.exe", "magnify.exe", "osk.exe",
        "snippingtool.exe", "cmd.exe", "powershell.exe", "powershell_ise.exe", "mmc.exe", "regedit.exe", "taskmgr.exe",
        "perfmon.exe", "resmon.exe", "msinfo32.exe", "cleanmgr.exe", "dfrgui.exe", "mstsc.exe", "wmplayer.exe", "hh.exe",
    };

    public static ProcessIdentity Of(RunningProcess process)
    {
        using var handle = PInvoke.OpenProcess_SafeHandle(
            PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)process.Key.Id);
        var path = handle.IsInvalid ? null : PathOf(handle);
        if (path is null)
        {
            return new ProcessIdentity(null, WithoutExtension(process.ImageName), "", ProgramLock.Windows) { IsNamedAfterItsFile = true };
        }

        var (name, company) = Describe(path);
        var isCritical = PInvoke.IsProcessCritical(handle, out var critical) && critical;
        return new ProcessIdentity(path, name ?? WithoutExtension(System.IO.Path.GetFileName(path)), company, LockOf(process, path, isCritical))
        {
            IsNamedAfterItsFile = name is null,
        };
    }

    public static bool IsPartOfWindows(string path) =>
        DefenderFolders.Any(folder => IsInside(path, folder))
        || (IsInside(path, WindowsFolder) && !ToolsInWindowsFolder.Contains(System.IO.Path.GetFileName(path)));

    private static ProgramLock LockOf(RunningProcess process, string path, bool isCritical)
    {
        if (process.Key.Id == Environment.ProcessId || IsInside(path, OwnFolder))
        {
            return ProgramLock.ShintView;
        }

        if (isCritical || IsPartOfWindows(path))
        {
            return ProgramLock.Windows;
        }

        return process.SessionId == OwnSession && CanBeClosed(process.Key.Id) ? ProgramLock.None : ProgramLock.Protected;
    }

    private static bool CanBeClosed(int id)
    {
        using var handle = PInvoke.OpenProcess_SafeHandle(PROCESS_ACCESS_RIGHTS.PROCESS_TERMINATE, false, (uint)id);
        return !handle.IsInvalid;
    }

    private static string? PathOf(Microsoft.Win32.SafeHandles.SafeFileHandle handle)
    {
        Span<char> buffer = stackalloc char[1024];
        var length = (uint)buffer.Length;
        return PInvoke.QueryFullProcessImageName(handle, PROCESS_NAME_FORMAT.PROCESS_NAME_WIN32, buffer, ref length)
            ? new string(buffer[..(int)length])
            : null;
    }

    private static (string? Name, string Company) Describe(string path)
    {
        try
        {
            var version = FileVersionInfo.GetVersionInfo(path);
            var name = version.FileDescription?.Trim();
            return (string.IsNullOrEmpty(name) ? null : name, version.CompanyName?.Trim() ?? "");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return (null, "");
        }
    }

    private static bool IsInside(string path, string folder) => path.StartsWith(folder, StringComparison.OrdinalIgnoreCase);

    private static string WithSeparator(string folder) => folder.TrimEnd('\\') + '\\';

    private static string WithoutExtension(string name) =>
        name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
}
