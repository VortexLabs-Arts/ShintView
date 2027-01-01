namespace ShintView.Core.Disk;

/// <param name="IsProven">The program or its uninstaller is really inside this folder.</param>
public sealed record ApplicationPlace(string Folder, string Application, bool IsProven);

public enum ProtectionKind
{
    None,
    Needed,
    Antivirus,
    Application,
}

/// <param name="Application">The only application found there, or null when there are several.</param>
public readonly record struct Protection(ProtectionKind Kind, string? Application = null);

/// <summary>
/// The one rule that says what may never go to the Recycle Bin. The display and the code that moves files both ask it.
/// </summary>
public sealed class ProtectedPlaces
{
    private readonly ApplicationPlace[] _applications;
    private readonly string[] _closed;
    private readonly string[] _personal;

    /// <param name="closed">Places locked with all their content and with the folders that hold them.</param>
    /// <param name="personal">Folders that must stay, but whose content belongs to the user.</param>
    /// <param name="files">Among them, the ones that hold documents, downloads and pictures.</param>
    public ProtectedPlaces(IEnumerable<ApplicationPlace> applications, IEnumerable<string> closed, IEnumerable<string> personal, IEnumerable<string> files)
    {
        _closed = [.. closed];
        _personal = [.. personal];
        string[] own = [.. files];

        // Some installers register a whole personal folder as theirs, or the folder they were started from.
        _applications =
        [
            .. applications.Where(place => !KnownFolders.IsShared(place.Folder)
                && !_personal.Any(folder => FolderPath.IsSameOrInside(folder, place.Folder))
                && (place.IsProven || !own.Any(folder => FolderPath.IsSameOrInside(place.Folder, folder))))
                .OrderByDescending(place => place.Folder.Length),
        ];
    }

    public static ProtectedPlaces None { get; } = new([], [], [], []);

    public bool IsLocked(string path) => Of(path).Kind != ProtectionKind.None;

    public Protection Of(string path)
    {
        if (_applications.FirstOrDefault(place => FolderPath.IsSameOrInside(path, place.Folder)) is { } around)
        {
            return new Protection(ProtectionKind.Application, around.Application);
        }

        if (KnownFolders.IsAntivirus(path))
        {
            return new Protection(ProtectionKind.Antivirus);
        }

        if (KnownFolders.IsLocked(path)
            || _closed.Any(place => FolderPath.IsSameOrInside(path, place) || FolderPath.IsSameOrInside(place, path))
            || _personal.Any(place => FolderPath.IsSameOrInside(place, path)))
        {
            return new Protection(ProtectionKind.Needed);
        }

        string[] inside =
        [
            .. _applications.Where(place => FolderPath.IsSameOrInside(place.Folder, path))
                .Select(place => place.Application).Distinct().Take(2),
        ];
        return inside.Length == 0 ? default : new Protection(ProtectionKind.Application, inside.Length == 1 ? inside[0] : null);
    }

    public bool IsSameAs(ProtectedPlaces other) => _applications.SequenceEqual(other._applications)
        && _closed.SequenceEqual(other._closed)
        && _personal.SequenceEqual(other._personal);
}
