namespace ShintView.Core.Disk;

public static class FolderPath
{
    public static bool IsSameOrInside(string path, string folder) => path.StartsWith(folder, StringComparison.OrdinalIgnoreCase)
        && (path.Length == folder.Length || path[folder.Length] == '\\');
}
