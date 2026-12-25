namespace ShintView.Core.Disk;

public static class OnlineFiles
{
    private const FileAttributes RecallOnOpen = (FileAttributes)0x0004_0000;
    private const FileAttributes RecallOnRead = (FileAttributes)0x0040_0000;

    // Opening one of these files downloads it.
    public static bool IsOnlineOnly(FileAttributes attributes) =>
        (attributes & (FileAttributes.Offline | RecallOnOpen | RecallOnRead)) != 0;

    public static bool IsListedOnline(FileAttributes attributes) => (attributes & RecallOnOpen) != 0;
}
