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
        AreMeasuresTrue() && AreCountsTrue() && AreNamesSupported() && IsRankTrue() && IsCauseTrue() && IsAsNegativeAsTheResults() && !Unverifiable().IsMatch(sentence)
        && (!Remaining().IsMatch(sentence) || Remaining().IsMatch($"{facts}")) && !NamesSomethingElse(others) && !SpeaksOfAnotherMeasure();

    private string[] Cited => [.. _mentions.SelectMany(mention => mention.Names).Distinct()];

    private bool IsInOrder(string[] cited) => cited.SequenceEqual(facts.Names.Where(cited.Contains));

    private bool AreMeasuresTrue()
    {
        var results = facts.Rows.Prepend(facts.Detail).Prepend(facts.Headline).OfType<string>()
            .SelectMany(line => EndOfSentence().Split(line))
            .SelectMany(line => GiveMeasures(line, [.. MentionsIn(line, facts.Names)], null))
            .ToHashSet();
        var implied = facts.Names is [var only] ? only : Rank().IsMatch(sentence) ? facts.Leader : null;
        return GiveMeasures(sentence, _mentions, implied).All(claim => results.Contains(claim)
            || ((_mentions.Length == 0 || NamesEveryResult()) && results.Contains((null, claim.Value))));
    }

    private bool AreCountsTrue()
    {
        var counted = SentenceGuard.CountsIn($"{facts}").ToLookup(count => count.Thing, count => count.Number);
        return SentenceGuard.CountsIn(sentence).All(count => !counted.Contains(count.Thing) || counted[count.Thing].Contains(count.Number))
            && (facts.Rows.Count == 0 || RequestedCount.In(sentence) is not { } shown || shown == facts.Rows.Count || counted.Any(count => count.Contains(shown)));
    }

    private bool NamesEveryResult() => facts.Names.Count > 1 && Cited.Length == facts.Names.Count;

    // Naming a program is already a claim: it needs its own value, or to follow the first of the results.
    private bool AreNamesSupported()
    {
        var cited = Cited;
        var measured = GiveMeasures(sentence, _mentions, null).Select(claim => claim.Name).ToHashSet();
        return cited.Length == 0 || facts.Names.Count == 1 || facts.Leader is not { } leader
            || (!Comparison().IsMatch(sentence) && cited.All(measured.Contains))
            || (cited[0] == leader && IsInOrder(cited) && (!Comparison().IsMatch(sentence) || (cited.Length > 1 && !Lowest().IsMatch(sentence))));
    }

    private bool IsAsNegativeAsTheResults()
    {
        var isNegative = Negation().IsMatch(sentence);
        return Negation().IsMatch(facts.Headline) ? isNegative || Closed().IsMatch(sentence) : !isNegative || _mentions.Length == 0;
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

        var cited = Cited;
        return cited.Length == 0 || (cited[0] == leader && !Contrast().IsMatch(sentence) && IsInOrder(cited));
    }

    private bool IsCauseTrue()
    {
        var isCause = Cause().IsMatch(sentence);
        var isDenied = Contrast().IsMatch(sentence);
        return (!isCause && !Slow().IsMatch(sentence))
            || (_mentions.Length > 0
                ? !isDenied && _mentions.All(mention => mention.Names is [var name] && name == facts.Culprit)
                : facts.ExplainsCause ? !isDenied : isDenied && !isCause);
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
          |l[ea]s?\ moins|most(?:ly)?|biggest|largest|heaviest|greediest|highest|hungriest|top|first|number\ one|main(?:ly)?|followed|ahead|least|smallest|\p{L}+iest
          |rempli\p{L}*|fill(?:s|ed|ing)?|c['’]est|it['’]s)\b
        """,
        RegexOptions.IgnoreCase | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Rank();

    [GeneratedRegex(@"\b(?:trop|beaucoup|[ée]norm\p{L}+|gourmande?s?|fortement|too much|a lot|lots|heav\p{L}+|huge|excessi\p{L}+|greedy|peu|l[ée]g[eè]re?s?|n[ée]gligeables?|little|barely|light)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Excess();

    [GeneratedRegex(@"\b(?:moins|petite?s?|derni[eè]re?s?|peu|l[ée]g[eè]re?s?|n[ée]gligeables?|least|smallest|less|last|little|barely|light|lightest)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Lowest();

    [GeneratedRegex(@"\b(?:pas|jamais|aucune?|mais|contrairement|plut[ôo]t|ni|not|never|no|but|unlike|rather|neither|nor|without)\b|n['’]t\b", RegexOptions.IgnoreCase)]
    private static partial Regex Contrast();

    [GeneratedRegex(@"\b(?:causes?|causent|caus[ée]e?s?|responsables?|coupables?|fautes?|parce|because|vien(?:t|nent) de|comes? from|due to|responsible|culprits?|fault|blame|reason|raison)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Cause();

    [GeneratedRegex(@"\b(?:ralenti\p{L}*|rame\p{L}*|lente?s?|bloqu\p{L}+|satur\p{L}+|frein\p{L}+|surcharg\p{L}+|slow\p{L}*|lag\p{L}*|block\p{L}*|overload\p{L}*)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Slow();

    [GeneratedRegex(@"\b(?:plus|moins|more|less|\p{L}+er)\b[^.;]*\b(?:que|qu|than)\b|\bdavantage\b", RegexOptions.IgnoreCase)]
    private static partial Regex Comparison();

    [GeneratedRegex(
        @"\bfois (?:plus|moins|la|le|celle|celui)\b|\btimes (?:more|less|as|the|that|\p{L}+er)\b|\b(?:chacune?s?|each|both|autant|pareil\p{L}*|as much|same|toute (?:la|ta|votre)|tout (?:le|ton|votre)|l['’]ensemble|all (?:of )?(?:the|your)|entire|whole|almost all|nearly all)\b",
        RegexOptions.IgnoreCase)]
    private static partial Regex Unverifiable();

    [GeneratedRegex(@"\b(?:rest(?:e|ent|ants?|antes?)|libres?|disponibles?|left|free|available|remain\p{L}*)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Remaining();

    [GeneratedRegex(@"\b(?:pas|jamais|aucune?|ni|not|never|no|neither|nor|cannot)\b|n['’]t\b", RegexOptions.IgnoreCase)]
    private static partial Regex Negation();

    [GeneratedRegex(@"\b(?:ferm[ée]e?s?|closed)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Closed();

    private sealed record Mention(int Place, string[] Names, string[] Words)
    {
        // "Visual Studio" is not "Visual Studio Code".
        public Mention Settle() => Names.Where(name => WordsNaming(name).Length == Words.Length).ToArray() is { Length: > 0 } exact ? this with { Names = exact } : this;
    }
}
