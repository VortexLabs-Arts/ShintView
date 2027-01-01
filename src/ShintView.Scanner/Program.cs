using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text.RegularExpressions;
using ShintView.Core.Disk.Ntfs;

namespace ShintView.Scanner;

internal static partial class Program
{
    private const uint OnlyWindowsFolder = 0x800;
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(15);

    private static int Main(string[] arguments)
    {
        if (!SetDefaultDllDirectories(OnlyWindowsFolder)
            || arguments is not [var drive, var pipeName]
            || !DrivePattern().IsMatch(drive)
            || !PipePattern().IsMatch(pipeName))
        {
            return 2;
        }

        try
        {
            using var pipe = new NamedPipeClientStream(
                ".", pipeName, PipeDirection.Out, PipeOptions.None, TokenImpersonationLevel.Identification);
            pipe.Connect(Patience);
            using var volume = new FileStream(
                $@"\\.\{drive}", FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, bufferSize: 0);
            using var target = new ScanStreamWriter(pipe);
            MasterFileTable.Copy(volume, target, CancellationToken.None);
            return 0;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or TimeoutException)
        {
            return 1;
        }
    }

    [GeneratedRegex(@"\A[A-Z]:\z")]
    private static partial Regex DrivePattern();

    [GeneratedRegex(@"\AShintView\.[0-9a-f]{32}\z")]
    private static partial Regex PipePattern();

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetDefaultDllDirectories(uint folders);
}
