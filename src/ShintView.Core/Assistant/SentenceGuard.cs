using System.Globalization;
using System.Text.RegularExpressions;

namespace ShintView.Core.Assistant;

public sealed record AiFacts(string Headline, string? Detail, IReadOnlyList<string> Rows)
{
    public override string ToString() => string.Join('\n', Rows.Prepend(Detail).Prepend(Headline).Where(line => line is not null));
}

public sealed record AiSentence(string? Text, bool WasRemoved)
{
    public static AiSentence None { get; } = new(null, WasRemoved: false);
}

public static partial class SentenceGuard
{
    private const int LongestSentence = 300;

    private static readonly Dictionary<string, int> Words = new(StringComparer.OrdinalIgnoreCase)
    {
        ["deux"] = 2, ["trois"] = 3, ["quatre"] = 4, ["cinq"] = 5, ["six"] = 6, ["sept"] = 7, ["huit"] = 8, ["neuf"] = 9, ["dix"] = 10,
        ["onze"] = 11, ["douze"] = 12, ["quinze"] = 15, ["vingt"] = 20, ["trente"] = 30, ["quarante"] = 40, ["cinquante"] = 50,
        ["soixante"] = 60, ["cent"] = 100, ["cents"] = 100, ["mille"] = 1000, ["moitié"] = 50, ["tiers"] = 33, ["quart"] = 25,
        ["two"] = 2, ["three"] = 3, ["four"] = 4, ["five"] = 5, ["seven"] = 7, ["eight"] = 8, ["nine"] = 9, ["ten"] = 10,
        ["eleven"] = 11, ["twelve"] = 12, ["fifteen"] = 15, ["twenty"] = 20, ["thirty"] = 30, ["forty"] = 40, ["fifty"] = 50,
        ["sixty"] = 60, ["hundred"] = 100, ["thousand"] = 1000, ["half"] = 50, ["third"] = 33, ["quarter"] = 25,
        ["million"] = 1_000_000, ["millions"] = 1_000_000, ["milliard"] = 1_000_000_000, ["milliards"] = 1_000_000_000, ["billion"] = 1_000_000_000,
    };

    public static AiSentence Check(string? written, string question, AiFacts facts)
    {
        var sentence = Spaces().Replace(Marks().Replace(written ?? "", ""), " ").Trim().Trim('"');
        if (sentence.Length == 0)
        {
            return AiSentence.None;
        }

        var known = NumbersIn($"{facts}\n{question}").Append(facts.Rows.Count).ToHashSet();
        var isSafe = sentence.Length <= LongestSentence && !Outside().IsMatch(sentence) && NumbersIn(sentence).All(known.Contains);
        return isSafe ? new AiSentence(sentence, WasRemoved: false) : new AiSentence(null, WasRemoved: true);
    }

    private static IEnumerable<decimal> NumbersIn(string text)
    {
        foreach (Match match in Number().Matches(text))
        {
            var digits = Group().Replace(match.Value, "").Replace(',', '.');
            yield return decimal.TryParse(digits, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number) ? number : decimal.MinusOne;
        }

        foreach (Match match in Word().Matches(text))
        {
            if (Words.TryGetValue(match.Value, out var number))
            {
                yield return number;
            }
        }
    }

    // Spaces between groups of three digits: 1 204 512 is one number.
    [GeneratedRegex(@"\d{1,3}(?:[\s\u00A0\u202F]\d{3})+(?!\d)(?:[.,]\d+)?|\d+(?:[.,]\d+)?")]
    private static partial Regex Number();

    [GeneratedRegex(@"[\s\u00A0\u202F]")]
    private static partial Regex Group();

    [GeneratedRegex(@"\p{L}+")]
    private static partial Regex Word();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"\*\*|__|`|^#+\s*|^\s*[-*]\s+", RegexOptions.Multiline)]
    private static partial Regex Marks();

    [GeneratedRegex(@"://|www\.|\S@\S|[A-Za-z]:\\|\\\\|\b[\w-]+\.(?:com|net|org|fr|io|ru|info|biz|xyz)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Outside();
}
