using ShintView.Core.Disk;
using ShintView.Core.Services;
using Windows.Win32;

namespace ShintView.Windows.Disk;

public sealed class WindowsDisk : IDiskActions
{
    public IReadOnlyList<DiskDrive> Drives =>
    [
        .. DriveInfo.GetDrives()
            .Where(drive => drive.DriveType is DriveType.Fixed or DriveType.Removable && drive.IsReady)
            .Select(drive => new DiskDrive(drive.Name, drive.VolumeLabel, drive.TotalSize - drive.TotalFreeSpace, drive.TotalSize)),
    ];

    public Task<DiskTree> ScanAsync(
        DiskDrive drive, bool readsProtected, IProgress<ScanProgress> progress, CancellationToken cancellation) =>
        throw new IOException();

    public Task<IReadOnlyList<FoundItem>> FindAsync(DiskTree tree, DiskFilter filter, CancellationToken cancellation) =>
        throw new IOException();

    public Task RecycleAsync(string path, CancellationToken cancellation) => throw new IOException();

    public unsafe void ShowInFolder(string path)
    {
        if (PInvoke.SHParseDisplayName(path, null, out var item, 0).Succeeded)
        {
            PInvoke.SHOpenFolderAndSelectItems(item, 0, null, 0);
            PInvoke.ILFree(item);
        }
    }

    public void Uninstall(string applicationId) => throw new IOException();
}
