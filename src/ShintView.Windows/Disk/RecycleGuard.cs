using System.IO.Enumeration;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;
using ShintView.Core.Disk;
using ShintView.Core.Services;
using ShintView.Windows.Programs;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Storage.FileSystem;

namespace ShintView.Windows.Disk;

public sealed record CheckedItem(string Path, uint Volume, ulong File, long Created);

[SupportedOSPlatform("windows10.0.17763")]
public static class RecycleGuard
{
    private const uint Fixed = 3;
    private const uint ReadAttributes = 0x80;
    private const int LongestPath = 240;
    private const string LongPath = @"\\?\";

    private static readonly Environment.SpecialFolder[] ClosedPlaces =
    [
        Environment.SpecialFolder.Windows,
        Environment.SpecialFolder.ProgramFiles,
        Environment.SpecialFolder.ProgramFilesX86,
        Environment.SpecialFolder.CommonApplicationData,
    ];

    private static readonly Environment.SpecialFolder[] PlacesOfPrograms =
    [
        Environment.SpecialFolder.UserProfile,
        Environment.SpecialFolder.ApplicationData,
        Environment.SpecialFolder.LocalApplicationData,
    ];

    private static readonly Environment.SpecialFolder[] KnownPlacesOfFiles =
    [
        Environment.SpecialFolder.DesktopDirectory,
        Environment.SpecialFolder.MyDocuments,
        Environment.SpecialFolder.MyMusic,
        Environment.SpecialFolder.MyPictures,
        Environment.SpecialFolder.MyVideos,
    ];

    private static readonly string[] OneDriveNames = ["OneDrive", "OneDriveConsumer", "OneDriveCommercial"];

    internal static string[] PersonalFolders => [.. PlacesOfPrograms.Select(Environment.GetFolderPath).Concat(PlacesOfFiles).SelectMany(BothPaths)];

    internal static string[] PlacesOfSettings =>
    [
        .. new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "LocalLow"),
        }.Select(RealPath).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase),
    ];

    private static IEnumerable<string> PlacesOfFiles => KnownPlacesOfFiles.Select(Environment.GetFolderPath)
        .Append(WindowsDisk.DownloadsFolder)
        .Concat(OneDriveNames.Select(name => Environment.GetEnvironmentVariable(name) ?? ""));

    public static RecycleResult Check(string path, out CheckedItem item) => Check(path, isOurs: false, out item);

    // The startup folder is protected like all the folders of Windows. Only a shortcut created by ShintView may leave it.
    internal static RecycleResult CheckOurs(string path, out CheckedItem item) => Check(path, isOurs: true, out item);

    private static RecycleResult Check(string path, bool isOurs, out CheckedItem item)
    {
        item = new CheckedItem("", 0, 0, 0);
        if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\", StringComparison.Ordinal))
        {
            return RecycleResult.NoBinOnThisDrive;
        }

        using var handle = Open(path);
        if (handle.IsInvalid)
        {
            return (WIN32_ERROR)Marshal.GetLastPInvokeError() is WIN32_ERROR.ERROR_FILE_NOT_FOUND or WIN32_ERROR.ERROR_PATH_NOT_FOUND
                ? RecycleResult.NotThere
                : RecycleResult.Refused;
        }

        if (Identify(handle) is not { } found)
        {
            return RecycleResult.NoBinOnThisDrive;
        }

        item = found;
        var real = found.Path;
        var attributes = File.GetAttributes(LongPath + real);
        if (OnlineFiles.IsOnlineOnly(attributes))
        {
            return RecycleResult.OnlyOnline;
        }

        if (attributes.HasFlag(FileAttributes.ReparsePoint) && new FileInfo(LongPath + real).LinkTarget is not null)
        {
            return RecycleResult.Link;
        }

        // Without its \\?\ prefix, Windows would read such a name as the one next to it.
        if (real.Split('\\').Any(name => name.EndsWith(' ') || name.EndsWith('.')))
        {
            return RecycleResult.Refused;
        }

        if (!isOurs && Places().IsLocked(real))
        {
            return RecycleResult.Locked;
        }

        if (PInvoke.GetDriveType(Path.GetPathRoot(real)!) != Fixed)
        {
            return RecycleResult.NoBinOnThisDrive;
        }

        if (real.Length >= PInvoke.MAX_PATH)
        {
            return RecycleResult.TooLongForTheBin;
        }

        var bin = BinSettings.Of(Path.GetPathRoot(real)!);
        if (!bin.IsOn)
        {
            return RecycleResult.NoBinOnThisDrive;
        }

        return attributes.HasFlag(FileAttributes.Directory) ? CheckContent(real, bin.Capacity)
            : new FileInfo(LongPath + real).Length < bin.Capacity ? RecycleResult.Done
            : RecycleResult.TooBigForTheBin;
    }

    internal static CheckedItem? Identify(string path)
    {
        using var handle = Open(path);
        return handle.IsInvalid ? null : Identify(handle);
    }

    public static string? RealPath(string path)
    {
        using var handle = Open(path, FILE_FLAGS_AND_ATTRIBUTES.FILE_FLAG_BACKUP_SEMANTICS);
        return handle.IsInvalid ? null : RealPathOf(handle);
    }

    private static CheckedItem? Identify(SafeFileHandle handle) =>
        RealPathOf(handle) is { } path && PInvoke.GetFileInformationByHandle(handle, out var file)
            ? new CheckedItem(
                path,
                file.dwVolumeSerialNumber,
                ((ulong)file.nFileIndexHigh << 32) | file.nFileIndexLow,
                ((long)file.ftCreationTime.dwHighDateTime << 32) | (uint)file.ftCreationTime.dwLowDateTime)
            : null;

    private static SafeFileHandle Open(
        string path,
        FILE_FLAGS_AND_ATTRIBUTES flags = FILE_FLAGS_AND_ATTRIBUTES.FILE_FLAG_BACKUP_SEMANTICS | FILE_FLAGS_AND_ATTRIBUTES.FILE_FLAG_OPEN_REPARSE_POINT) => PInvoke.CreateFile(
        LongPath + path,
        ReadAttributes,
        FILE_SHARE_MODE.FILE_SHARE_READ | FILE_SHARE_MODE.FILE_SHARE_WRITE | FILE_SHARE_MODE.FILE_SHARE_DELETE,
        null,
        FILE_CREATION_DISPOSITION.OPEN_EXISTING,
        flags,
        null);

    public static ProtectedPlaces Places() => new(
        InstalledPrograms.Places.SelectMany(place => BothPaths(place.Folder).Select(folder => place with { Folder = folder })),
        ClosedPlaces.Select(Environment.GetFolderPath)
            .Append(AppContext.BaseDirectory)
            .Append(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ShintView"))
            .SelectMany(BothPaths),
        PersonalFolders,
        PlacesOfFiles.SelectMany(BothPaths));

    private static RecycleResult CheckContent(string folder, long capacity)
    {
        try
        {
            var everything = new FileSystemEnumerable<FileSystemInfo>(
                LongPath + folder,
                (ref FileSystemEntry entry) => entry.ToFileSystemInfo(),
                new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = false, RecurseSubdirectories = true })
            {
                ShouldRecursePredicate = (ref FileSystemEntry entry) =>
                    !entry.Attributes.HasFlag(FileAttributes.ReparsePoint) || entry.ToFileSystemInfo().LinkTarget is null,
            };
            long size = 0;
            foreach (var item in everything)
            {
                size += item is FileInfo file ? file.Length : 0;
                if (size >= capacity)
                {
                    return RecycleResult.TooBigForTheBin;
                }

                if (item.FullName.Length - LongPath.Length > LongestPath)
                {
                    return RecycleResult.TooLongForTheBin;
                }

                if (OnlineFiles.IsOnlineOnly(item.Attributes))
                {
                    return RecycleResult.OnlyOnline;
                }

                if (item.Attributes.HasFlag(FileAttributes.Directory) && KnownFolders.IsLocked(item.FullName[LongPath.Length..]))
                {
                    return RecycleResult.Locked;
                }
            }

            return RecycleResult.Done;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return RecycleResult.Refused;
        }
    }

    private static unsafe string? RealPathOf(SafeHandle handle)
    {
        var buffer = new char[32_768];
        fixed (char* start = buffer)
        {
            var length = PInvoke.GetFinalPathNameByHandle(
                (HANDLE)handle.DangerousGetHandle(), start, (uint)buffer.Length, GETFINALPATHNAMEBYHANDLE_FLAGS.VOLUME_NAME_DOS);
            var path = new string(start, 0, (int)Math.Min(length, (uint)buffer.Length));
            return path.StartsWith(LongPath, StringComparison.Ordinal) && path.Length > LongPath.Length + 2 && path[LongPath.Length + 1] == ':'
                ? path[LongPath.Length..]
                : null;
        }
    }

    internal static IEnumerable<string> BothPaths(string place) => Path.IsPathFullyQualified(place)
        ? new[] { Path.GetFullPath(place), RealPath(place) }.OfType<string>().Select(path => path.TrimEnd('\\')).Distinct(StringComparer.OrdinalIgnoreCase)
        : [];
}
