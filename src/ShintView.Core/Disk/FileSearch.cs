using System.Buffers;
using System.Globalization;
using ShintView.Core.Services;

namespace ShintView.Core.Disk;

public sealed record FileSearch(FileCategory? Category, bool IsOld, string? Name)
{
    public const int MostFiles = 200;
    private const int ShortestName = 2;
    private const long WorthShowing = 1 << 20;
    private static readonly SearchValues<char> PathMarks = SearchValues.Create("\\/:*?\"<>|");

    public bool IsPrecise => Name is not null;

    public static string? ReadName(string? text) =>
        text?.Trim() is { Length: >= ShortestName and <= 200 } name && name.AsSpan().IndexOfAny(PathMarks) < 0
            && !name.Any(char.IsControl) && WordsOf(name).Length > 0 ? name : null;

    public IReadOnlyList<FoundItem> In(DiskTree tree, DateTime now)
    {
        var minimum = Name is not null ? 0 : Category is null && IsOld ? DiskFinder.LargeSize : WorthShowing;
        var words = Name is null ? [] : WordsOf(Name);
        if (Name is not null && words.Length == 0)
        {
            return [];
        }

        return
        [
            .. DiskFinder.Files(tree, minimum)
                .Where(node => (Category is not { } category || tree.Category(node) == category)
                    && (!IsOld || tree.Modified(node) < now.AddYears(-1))
                    && words.All(word => Contains(tree.Name(node), word)))
                .OrderByDescending(tree.Size)
                .Take(MostFiles)
                .Select(node => DiskFinder.Describe(tree, node)),
        ];
    }

    private static string[] WordsOf(string name) =>
        [.. name.Split([' ', '_', '-', '.'], StringSplitOptions.RemoveEmptyEntries).Where(word => word.Any(char.IsLetterOrDigit))];

    private static bool Contains(string name, string word) => CultureInfo.InvariantCulture.CompareInfo.IndexOf(
        name, word, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
}
