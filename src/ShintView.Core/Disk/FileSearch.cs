using System.Buffers;
using System.Globalization;
using System.Text;
using ShintView.Core.Services;

namespace ShintView.Core.Disk;

public sealed record FileSearch(FileCategory? Category, bool IsOld, string? Name)
{
    public const int MostFiles = 200;
    private const int ShortestName = 2;
    private const int ShortestProof = 4;
    private const long WorthShowing = 1 << 20;
    private static readonly SearchValues<char> PathMarks = SearchValues.Create("\\/:*?\"<>|");

    public bool IncludesFolders { get; init; }

    public bool IsPrecise => Name is not null;

    public static string? ReadName(string? text) =>
        text?.Trim() is { Length: >= ShortestName and <= 200 } name && name.AsSpan().IndexOfAny(PathMarks) < 0
            && !name.Any(char.IsControl) && WordsOf(name).Length > 0 ? name : null;

    public bool IsNamedBy(string? question, FoundItem file)
    {
        var words = LettersOf(Path.GetFileNameWithoutExtension(file.Name));
        return IsPrecise && question is not null && words.Sum(word => word.Length) >= ShortestProof
            && words.All(LettersOf(question).ToHashSet(StringComparer.OrdinalIgnoreCase).Contains);
    }

    public IReadOnlyList<FoundItem> In(DiskTree tree, DateTime now, Func<FoundItem, bool>? isOffered = null) =>
    [
        .. Matches(tree, now)
            .Order(DiskOrder.BiggestFirst.Of(tree))
            .Select(node => DiskFinder.Describe(tree, node))
            .Where(item => isOffered?.Invoke(item) ?? true)
            .Take(MostFiles),
    ];

    public FoundItems In(DiskTree tree, DateTime now, DiskOrder order, CancellationToken cancellation)
    {
        var matches = Matches(tree, now).TakeWhile(_ => !cancellation.IsCancellationRequested).ToArray();
        cancellation.ThrowIfCancellationRequested();
        return new([.. matches.Order(order.Of(tree)).Take(MostFiles).Select(node => DiskFinder.Describe(tree, node))]) { Total = matches.Length };
    }

    private IEnumerable<int> Matches(DiskTree tree, DateTime now)
    {
        var minimum = Name is not null ? 0 : Category is null && IsOld ? DiskFinder.LargeSize : WorthShowing;
        var words = Name is null ? [] : WordsOf(Name);
        return Name is not null && words.Length == 0
            ? []
            : DiskFinder.Files(tree, minimum, IncludesFolders)
                .Where(node => (Category is not { } category || tree.Category(node) == category)
                    && (!IsOld || tree.Modified(node) < now.AddYears(-1))
                    && Contains(tree.NameSpan(node), words));
    }

    private static string[] WordsOf(string name) =>
        [.. name.Split([' ', '_', '-', '.'], StringSplitOptions.RemoveEmptyEntries).Where(word => word.Any(char.IsLetterOrDigit))];

    private static string[] LettersOf(string text) =>
        new string([.. text.Select(letter => char.IsLetterOrDigit(letter) ? letter : ' ')]).Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static bool Contains(ReadOnlySpan<char> name, string[] words)
    {
        var isPlain = Ascii.IsValid(name);
        foreach (var word in words)
        {
            var isThere = isPlain && Ascii.IsValid(word)
                ? name.Contains(word, StringComparison.OrdinalIgnoreCase)
                : CultureInfo.InvariantCulture.CompareInfo.IndexOf(name, word, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
            if (!isThere)
            {
                return false;
            }
        }

        return true;
    }
}
