namespace ShintView.Core.Assistant;

/// <summary>Looks for words in a text already made plain. "chang*" stands for every word that starts so.</summary>
internal sealed class PlainSearch(string words, params string[] expressions)
{
    private readonly string[] _searched =
    [
        .. words.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Concat(expressions)
            .Select(word => word.EndsWith('*') ? $" {word[..^1]}" : $" {word} "),
    ];

    public bool IsIn(string text) => CountIn(text) > 0;

    public int CountIn(string text) => _searched.Count(word => $" {text} ".Contains(word, StringComparison.Ordinal));

    /// <summary>Where the first of these words is, or -1.</summary>
    public int PlaceIn(string text) =>
        _searched.Select(word => $" {text} ".IndexOf(word, StringComparison.Ordinal)).Where(place => place >= 0).DefaultIfEmpty(-1).Min();

    /// <summary>The length of these words at the start of the text, or 0.</summary>
    public int StartOf(string text) => _searched.Where(word => $" {text} ".StartsWith(word, StringComparison.Ordinal))
        .Select(word => word.EndsWith(' ') ? word.Length - 1 : word.Length).DefaultIfEmpty(0).Max();
}
