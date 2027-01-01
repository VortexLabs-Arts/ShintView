using System.Collections.Frozen;

namespace ShintView.Core.Disk;

public static class FileClassifier
{
    private static readonly FrozenDictionary<string, FileCategory> Extensions = Group(
        (FileCategory.Videos, "mp4 mkv avi mov wmv flv webm m4v mpg mpeg ts m2ts mts vob 3gp ogv"),
        (FileCategory.Images, "jpg jpeg jpe png gif bmp tif tiff webp heic heif avif raw cr2 cr3 nef arw dng orf rw2 psd psb svg ico xcf kra"),
        (FileCategory.Documents, "doc docx docm odt rtf txt md pdf epub xls xlsx xlsm ods csv ppt pptx odp one pst ost xml json html htm log mp3 flac wav aac m4a ogg opus wma aiff mid"),
        (FileCategory.Archives, "zip rar 7z tar gz bz2 xz zst cab iso img vhd vhdx vmdk vdi wim esd dmg"),
        (FileCategory.Applications, "exe msi msix appx msixbundle appxbundle dll ocx jar apk com bat cmd ps1"),
        (FileCategory.System, "sys drv dmp etl evtx mui cat inf tmp"),
        (FileCategory.Games, "pak vpk uasset ucas utoc bsa ba2 rpf wad unity3d forge"));

    private static readonly FrozenDictionary<string, FileCategory> Folders = new Dictionary<string, FileCategory>
    {
        ["windows"] = FileCategory.System,
        ["$recycle.bin"] = FileCategory.System,
        ["system volume information"] = FileCategory.System,
        ["recovery"] = FileCategory.System,
        ["program files"] = FileCategory.Applications,
        ["program files (x86)"] = FileCategory.Applications,
        ["windowsapps"] = FileCategory.Applications,
        ["steamapps"] = FileCategory.Games,
        ["epic games"] = FileCategory.Games,
        ["xboxgames"] = FileCategory.Games,
        ["riot games"] = FileCategory.Games,
        ["gog games"] = FileCategory.Games,
        ["ubisoft game launcher"] = FileCategory.Games,
        ["battle.net"] = FileCategory.Games,
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    public static FileCategory? OfFolder(ReadOnlySpan<char> name, FileCategory? parent, bool isAtRoot)
    {
        if (!Folders.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(name, out var category))
        {
            return parent;
        }

        return category == FileCategory.Games || isAtRoot ? category : parent;
    }

    private static readonly FrozenSet<string> PersonalDocuments =
        "doc docx docm odt rtf pdf epub xls xlsx xlsm ods ppt pptx odp one pst ost kdbx sav".Split(' ').ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>Whether someone may have made this file, unlike the pictures and the texts that programs keep for themselves.</summary>
    public static bool IsPersonal(string name)
    {
        var extension = Path.GetExtension(name).TrimStart('.');
        return PersonalDocuments.Contains(extension)
            || extension.Equals("jpg", StringComparison.OrdinalIgnoreCase)
            || OfFile(name, null) == FileCategory.Videos;
    }

    public static FileCategory OfFile(ReadOnlySpan<char> name, FileCategory? folder)
    {
        if (folder is { } known)
        {
            return known;
        }

        var dot = name.LastIndexOf('.');
        return dot >= 0 && Extensions.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(name[(dot + 1)..], out var category)
            ? category
            : FileCategory.Other;
    }

    private static FrozenDictionary<string, FileCategory> Group(params (FileCategory Category, string Extensions)[] groups) => groups
        .SelectMany(group => group.Extensions.Split(' ').Select(extension => (extension, group.Category)))
        .ToFrozenDictionary(pair => pair.extension, pair => pair.Category, StringComparer.OrdinalIgnoreCase);
}
