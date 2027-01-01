using System.Globalization;
using System.Text.RegularExpressions;
using ShintView.Core.Programs;

namespace ShintView.Core.Assistant;

public sealed record AiFacts(string Headline, string? Detail, IReadOnlyList<string> Rows)
{
    // In the order of the results.
    public IReadOnlyList<string> Names { get; init; } = [];

    // The program or the kind of file that the results put first, if they do.
    public string? Leader { get; init; }

    // The program that the diagnosis holds responsible, if there is one.
    public string? Culprit { get; init; }

    public bool ExplainsCause { get; init; }

    public override string ToString() => string.Join('\n', Rows.Prepend(Detail).Prepend(Headline).Where(line => line is not null));
}

public sealed record AiSentence(string? Text, bool WasRemoved)
{
    public static AiSentence None { get; } = new(null, WasRemoved: false);
}

internal sealed record Measured(decimal Number, string Unit, bool IsTotal);

public static partial class SentenceGuard
{
    private const int LongestSentence = 300;

    private static readonly Dictionary<string, int> Words = new(StringComparer.OrdinalIgnoreCase)
    {
        ["zéro"] = 0, ["deux"] = 2, ["trois"] = 3, ["quatre"] = 4, ["cinq"] = 5, ["six"] = 6, ["sept"] = 7, ["huit"] = 8, ["neuf"] = 9, ["dix"] = 10,
        ["onze"] = 11, ["douze"] = 12, ["treize"] = 13, ["quatorze"] = 14, ["quinze"] = 15, ["seize"] = 16, ["vingt"] = 20, ["vingts"] = 20,
        ["trente"] = 30, ["quarante"] = 40, ["cinquante"] = 50, ["soixante"] = 60, ["septante"] = 70, ["huitante"] = 80, ["octante"] = 80,
        ["nonante"] = 90, ["cent"] = 100, ["cents"] = 100, ["mille"] = 1000, ["moitié"] = 50, ["tiers"] = 33, ["quart"] = 25, ["quarts"] = 25,
        ["dizaine"] = 10, ["dizaines"] = 10, ["douzaine"] = 12, ["quinzaine"] = 15, ["vingtaine"] = 20, ["trentaine"] = 30, ["cinquantaine"] = 50,
        ["centaine"] = 100, ["centaines"] = 100, ["millier"] = 1000, ["milliers"] = 1000, ["double"] = 2, ["triple"] = 3,
        ["zero"] = 0, ["two"] = 2, ["three"] = 3, ["four"] = 4, ["five"] = 5, ["seven"] = 7, ["eight"] = 8, ["nine"] = 9, ["ten"] = 10,
        ["eleven"] = 11, ["twelve"] = 12, ["thirteen"] = 13, ["fourteen"] = 14, ["fifteen"] = 15, ["sixteen"] = 16, ["seventeen"] = 17,
        ["eighteen"] = 18, ["nineteen"] = 19, ["twenty"] = 20, ["thirty"] = 30, ["forty"] = 40, ["fifty"] = 50, ["sixty"] = 60,
        ["seventy"] = 70, ["eighty"] = 80, ["ninety"] = 90, ["hundred"] = 100, ["hundreds"] = 100, ["thousand"] = 1000, ["thousands"] = 1000,
        ["half"] = 50, ["third"] = 33, ["thirds"] = 33, ["quarter"] = 25, ["quarters"] = 25, ["dozen"] = 12, ["dozens"] = 12, ["twice"] = 2,
        ["million"] = 1_000_000, ["millions"] = 1_000_000, ["milliard"] = 1_000_000_000, ["milliards"] = 1_000_000_000, ["billion"] = 1_000_000_000,
        ["billions"] = 1_000_000_000,
    };

    public static AiSentence Check(string? written, string question, AiFacts facts, IReadOnlyList<AiSubject>? others = null)
    {
        var text = Spaces().Replace(Marks().Replace(written ?? "", ""), " ").Trim().Trim('"');
        if (text.Length == 0)
        {
            return AiSentence.None;
        }

        var known = NumbersIn($"{facts}").Append(facts.Rows.Count).ToHashSet();
        var sentence = InternalNumber().Replace(PlainName.Of(text, int.MaxValue), found => known.Contains(Read(found.Groups["number"].Value)) ? found.Value : "");
        var isSafe = sentence.Length <= LongestSentence
            && !Outside().IsMatch(sentence)
            && !Claim().IsMatch(sentence)
            && !sentence.Any(IsOddNumber)
            && NumbersIn(sentence).All(known.Contains)
            && Dotted().Matches(sentence).All(name => $"{facts}\n{question}".Contains(name.Value, StringComparison.OrdinalIgnoreCase))
            && new SentenceClaims(sentence, facts).AreTrue(others ?? []);
        return isSafe ? new AiSentence(sentence, WasRemoved: false) : new AiSentence(null, WasRemoved: true);
    }

    // The value, its unit, and whether it is only a total: "6.2 GB of 16 GB".
    internal static IEnumerable<(int Place, Measured Value)> MeasuresIn(string text) =>
        from Match match in Measure().Matches(text)
        let number = match.Groups["number"].Value
        where char.IsAsciiDigit(number[0]) || Words.ContainsKey(number)
        select (match.Index, new Measured(
            Words.TryGetValue(number, out var word) ? word : Read(number),
            UnitOf(match.Groups["unit"].Value),
            BeforeTotal().IsMatch(text[..match.Index])));

    // "7 programs" is the pair (program, 7).
    internal static IEnumerable<(string Thing, decimal Number)> CountsIn(string text) =>
        from Match match in Count().Matches(text)
        let number = match.Groups["number"].Value
        where char.IsAsciiDigit(number[0]) || Words.ContainsKey(number)
        select (PlainWords.Of(match.Groups["thing"].Value).TrimEnd('s'), Words.TryGetValue(number, out var word) ? word : Read(number));

    private static bool IsOddNumber(char letter) =>
        char.GetUnicodeCategory(letter) is UnicodeCategory.OtherNumber or UnicodeCategory.LetterNumber || (char.IsDigit(letter) && !char.IsAsciiDigit(letter));

    private static IEnumerable<decimal> NumbersIn(string text)
    {
        foreach (Match match in Number().Matches(text))
        {
            yield return Read(match.Value);
        }

        foreach (Match match in Word().Matches(text))
        {
            if (Words.TryGetValue(match.Value, out var number))
            {
                yield return number;
            }
        }
    }

    private static string UnitOf(string unit)
    {
        var letters = PlainWords.Of(unit);
        return letters.Length == 0 || letters.StartsWith("pour", StringComparison.Ordinal) || letters.StartsWith("percent", StringComparison.Ordinal) ? unit is "€" or "$" or "°" ? unit : "%"
            : Bytes().IsMatch(letters) ? letters[..1]
            : letters.Length > 3 ? letters.TrimEnd('s') : letters;
    }

    private static decimal Read(string number) =>
        decimal.TryParse(Group().Replace(number, "").Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var read)
            ? read
            : decimal.MinusOne;

    // Spaces between groups of three digits: 1 204 512 is one number.
    [GeneratedRegex(@"\d{1,3}(?:[\s\u00A0\u202F]\d{3})+(?!\d)(?:[.,]\d+)?|\d+(?:[.,]\d+)?")]
    private static partial Regex Number();

    [GeneratedRegex(@"(?<number>\d{1,3}(?:[\s\u00A0\u202F]\d{3})+|\d+(?:[.,]\d+)?|(?<!\p{L})\p{L}+)[\s\u00A0\u202F]+(?=(?<thing>\p{L}{3,}))")]
    private static partial Regex Count();

    [GeneratedRegex(
        """
        (?<number>\d{1,3}(?:[\s\u00A0\u202F]\d{3})+(?!\d)(?:[.,]\d+)?|\d+(?:[.,]\d+)?|(?<!\p{L})\p{L}+)[\s\u00A0\u202F]*
        (?<unit>[%€$°]|(?:pour[\ -]cent|percent
          |[kmgt]i?[ob]|(?:kilo|m[ée]ga|giga|t[ée]ra)(?:octet|byte)?s?|gigs?|megs?
          |secondes?|seconds?|minutes?|min|heures?|hours?|h|jours?|days?|semaines?|weeks?|mois|months?|ans?|ann[ée]es?|years?
          |[kmg]?hz|fps|watts?|w|euros?|dollars?)\b)
        """,
        RegexOptions.IgnoreCase | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Measure();

    [GeneratedRegex("^(?:[kmgt]i?[ob]|(?:kilo|mega|giga|tera)(?:octet|byte)?s?|gigs?|megs?)$")]
    private static partial Regex Bytes();

    [GeneratedRegex(@"\b(?:sur|of)\s+(?:(?:un|a)\s+total\s+(?:de|of)\s+|les\s+|the\s+|vos\s+|your\s+)?$", RegexOptions.IgnoreCase)]
    private static partial Regex BeforeTotal();

    [GeneratedRegex(@"[\s\u00A0\u202F]")]
    private static partial Regex Group();

    [GeneratedRegex(@"\s*\((?:n[°o]\s*)?(?<number>\d{3,})\)")]
    private static partial Regex InternalNumber();

    [GeneratedRegex(@"\p{L}+")]
    private static partial Regex Word();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"\*\*|__|`|^#+\s*|^\s*[-*]\s+", RegexOptions.Multiline)]
    private static partial Regex Marks();

    [GeneratedRegex(@"://|www\.|\S@\S|[A-Za-z]:\\|\\\\|\b[\w-]+\.(?:com|net|org|fr|io|ru|info|biz|xyz)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Outside();

    [GeneratedRegex(@"\b[\w-]+(?:\.[\w-]+)*\.\p{L}{2,}\b")]
    private static partial Regex Dotted();

    // A sentence is only written after a question that changes nothing, so an AI that says it acted is wrong.
    [GeneratedRegex(
        """
        \b(?:j['’]ai|nous\ avons|on\ a|shintview\ a|(?:a|ont)\ (?:bien\ )?été|je\ viens\ de|je\ vais)\ (?:\p{L}+\ )?
          (?:ferm|supprim|effac|désinstall|désactiv|réactiv|activ|arrêt|déplac|vid[eé]|nettoy|libér|chang|mis\b|mettre)
        | \b(?:I|we|shintview|has|have|was|were)(?:['’](?:ve|ll|m))?\ (?:\p{L}+\ ){0,2}
          (?:clos(?:e|ed|ing)|delet(?:e|ed|ing)|remov(?:e|ed|ing)|mov(?:e|ed|ing)|stopp(?:ed|ing)|uninstall(?:ed|ing)?|disabl(?:e|ed|ing)|clean(?:ed|ing)?|empti(?:ed)|freed|changed)\b
        """,
        RegexOptions.IgnoreCase | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Claim();
}
