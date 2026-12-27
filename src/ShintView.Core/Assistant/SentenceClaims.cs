using System.Text.RegularExpressions;
using ShintView.Core.Programs;

namespace ShintView.Core.Assistant;

// When a claim cannot be checked against the results, it counts as false.
internal sealed partial class SentenceClaims(string sentence, AiFacts facts)
{
    private static readonly HashSet<string> CommonCapitals =
        ["pc", "ram", "cpu", "gpu", "ssd", "ia", "ai", "go", "mo", "ko", "to", "gb", "mb", "kb", "tb", "windows", "shintview", "corbeille", "recycle", "bin", "internet"];

    private static readonly string[][] Measures = [["memoire", "memory", "ram"], ["processeur", "processor", "cpu"]];

    private readonly string _words = PlainWords.Of(sentence);
    private readonly string _known = PlainWords.Of($"{facts}".Replace('\n', ' '));
    private readonly Mention[] _mentions = [.. MentionsIn(sentence, facts.Names)];

    public bool AreTrue(IReadOnlyList<AiSubject> others) =>
        AreMeasuresTrue() && IsRankTrue() && IsCauseTrue() && !NamesSomethingElse(others) && !SpeaksOfAnotherMeasure();

    private bool AreMeasuresTrue()
    {
        var results = facts.Rows.Prepend(facts.Detail).Prepend(facts.Headline).OfType<string>()
            .SelectMany(line => EndOfSentence().Split(line))
            .SelectMany(line => GiveMeasures(line, [.. MentionsIn(line, facts.Names)], null))
            .ToHashSet();
        var implied = facts.Names is [var only] ? only : Rank().IsMatch(sentence) ? facts.Leader : null;
        return GiveMeasures(sentence, _mentions, implied).All(claim => results.Contains(claim) || (_mentions.Length == 0 && results.Contains((null, claim.Value))));
    }

    private bool IsRankTrue()
    {
        var isRank = Rank().IsMatch(sentence);
        if (!isRank && (_mentions.Length == 0 || !Excess().IsMatch(sentence)))
        {
            return true;
        }

        if (facts.Leader is not { } leader || Lowest().IsMatch(sentence))
        {
            return false;
        }

        var cited = _mentions.SelectMany(mention => mention.Names).Distinct().ToArray();
        return cited.Length == 0 || (cited[0] == leader && !Contrast().IsMatch(sentence) && cited.SequenceEqual(facts.Names.Where(cited.Contains)));
    }

    private bool IsCauseTrue()
    {
        var isCause = Cause().IsMatch(sentence);
        return (!isCause && !Slow().IsMatch(sentence))
            || (_mentions.Length > 0
                ? !Contrast().IsMatch(sentence) && _mentions.All(mention => mention.Names is [var name] && name == facts.Culprit)
                : !isCause || facts.ExplainsCause);
    }

    private bool NamesSomethingElse(IReadOnlyList<AiSubject> others) =>
        others.Any(other => IsNamed(other.Name, _words) && !IsNamed(other.Name, _known))
        || (ProgramNames.KnownIn(sentence) is { } program && !PlainWords.Contains(_known, PlainWords.Of(program.Name)))
        || InnerCapital().Matches(sentence).Select(word => PlainWords.Of(word.Value)).Any(word => !CommonCapitals.Contains(word) && !PlainWords.Contains(_known, word));

    private bool SpeaksOfAnotherMeasure() =>
        Measures.Any(measure => Has(_known, measure)) && Measures.Any(measure => Has(_words, measure) && !Has(_known, measure));

    private static bool Has(string words, string[] synonyms) => synonyms.Any(word => PlainWords.Contains(words, word));

    private static bool IsNamed(string name, string words) =>
        ProgramNames.TellingWordsOf(name) is { Length: > 0 } telling && telling.All(word => PlainWords.Contains(words, word));

    private static IEnumerable<(string? Name, Measured Value)> GiveMeasures(string text, Mention[] mentions, string? implied)
    {
        foreach (var (place, value) in SentenceGuard.MeasuresIn(text))
        {
            var owner = mentions.LastOrDefault(mention => mention.Place < place) ?? mentions.FirstOrDefault();
            foreach (var name in owner is null ? Enumerable.Repeat(implied, 1) : owner.Names)
            {
                yield return (name, value);
            }
        }
    }

    private static IEnumerable<Mention> MentionsIn(string text, IReadOnlyList<string> names)
    {
        Mention? current = null;
        var end = 0;
        foreach (Match match in Word().Matches(text))
        {
            var word = PlainWords.Of(match.Value);
            string[] found = [.. names.Where(name => WordsNaming(name).Any(other => Singular(other) == Singular(word)))];
            var both = current is null || text[end..match.Index].Trim().Length > 0 ? [] : current.Names.Intersect(found).ToArray();
            if (current is not null && both.Length > 0)
            {
                current = current with { Names = both, Words = [.. current.Words, word] };
            }
            else
            {
                if (current is not null)
                {
                    yield return current.Settle();
                }

                current = found.Length > 0 ? new Mention(match.Index, found, [word]) : null;
            }

            end = match.Index + match.Length;
        }

        if (current is not null)
        {
            yield return current.Settle();
        }
    }

    private static string[] WordsNaming(string name) => ProgramNames.TellingWordsOf(name) is { Length: > 0 } telling ? telling : ProgramNames.WordsOf(name);

    private static string Singular(string word) => word.TrimEnd('s', 'x');

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex Word();

    [GeneratedRegex(@"(?<=[.!?])\s+")]
    private static partial Regex EndOfSentence();

    [GeneratedRegex(@"(?<=[\p{L}\p{N},;:'’()«»-]\s*)(?<![\p{L}\p{N}])\p{Lu}[\p{L}\p{N}]+")]
    private static partial Regex InnerCapital();

    [GeneratedRegex(
        """
        \b(?:l[ea]s?\ plus|(?:le|la|les|du|des|vos|votre|son|ses)\ (?:\p{L}+\ )?plus|premi[eè]re?s?|en\ t[êe]te|num[ée]ro\ (?:un|1)|principa\p{L}+|surtout|suivie?s?|devant|domin\p{L}+|majorit\p{L}+
          |l[ea]s?\ moins|most(?:ly)?|biggest|largest|heaviest|greediest|highest|hungriest|top|first|number\ one|main(?:ly)?|followed|ahead|least|smallest|\p{L}+iest)\b
        """,
        RegexOptions.IgnoreCase | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Rank();

    [GeneratedRegex(@"\b(?:trop|beaucoup|[ée]norm\p{L}+|gourmande?s?|fortement|too much|a lot|lots|heav\p{L}+|huge|excessi\p{L}+|greedy|peu|l[ée]g[eè]re?s?|n[ée]gligeables?|little|barely|light)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Excess();

    [GeneratedRegex(@"\b(?:moins|petite?s?|derni[eè]re?s?|peu|l[ée]g[eè]re?s?|n[ée]gligeables?|least|smallest|less|last|little|barely|light|lightest)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Lowest();

    [GeneratedRegex(@"\b(?:pas|jamais|aucune?|mais|contrairement|plut[ôo]t|ni|not|never|no|but|unlike|rather|neither|nor|without)\b|n['’]t\b", RegexOptions.IgnoreCase)]
    private static partial Regex Contrast();

    [GeneratedRegex(@"\b(?:causes?|causent|caus[ée]e?s?|responsables?|coupables?|fautes?|parce|because|due to|responsible|culprits?|fault|blame|reason|raison)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Cause();

    [GeneratedRegex(@"\b(?:ralenti\p{L}*|rame\p{L}*|lente?s?|bloqu\p{L}+|satur\p{L}+|rempli\p{L}*|surcharg\p{L}+|slow\p{L}*|lag\p{L}*|block\p{L}*|overload\p{L}*|fill(?:s|ing)?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Slow();

    private sealed record Mention(int Place, string[] Names, string[] Words)
    {
        // "Visual Studio" is not "Visual Studio Code".
        public Mention Settle() => Names.Where(name => WordsNaming(name).Length == Words.Length).ToArray() is { Length: > 0 } exact ? this with { Names = exact } : this;
    }
}
