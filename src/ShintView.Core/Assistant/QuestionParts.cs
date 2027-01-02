using System.Text.RegularExpressions;
using ShintView.Core.Programs;

namespace ShintView.Core.Assistant;

/// <summary>Cuts "give me my processor, then close Discord" into its requests. A doubt never cuts: the question stays whole.</summary>
public static partial class QuestionParts
{
    public const int Most = 3;
    private const int ShortestUnknown = 3;

    private static readonly PlainSearch Commands = new(
        "donne* dis dites montre* affiche* liste* fais fait cherche* trouve* explique* traduis ecris envoie* raconte* give tell show list find explain write translate send make check verifie*");

    private static readonly PlainSearch Questions = new(
        "quel quels quelle quelles qui qu pourquoi combien comment est what which who why how is are do does did has have when", "c est quoi", "il y a", "il me reste", "j ai quoi", "what s", "ai je");

    private static readonly PlainSearch Orders = new(
        "ferme* quitte* arrete* supprime* efface* desinstalle* empeche* desactive* reactive* active* coupe* passe* mets mettre enleve* analyse* relance* close quit stop delete remove uninstall disable enable turn switch scan");

    private static readonly PlainSearch Polite = new(
        "et and puis ensuite apres aussi enfin then also please stp svp alors", "tu peux", "peux tu", "pourrais tu", "can you", "could you", "je veux", "je voudrais", "j aimerais", "i want", "i d like", "s il te plait", "me", "moi");

    private static readonly PlainSearch Articles = new("le la les l mon ma mes the my");

    private static readonly PlainSearch Strong = new("puis ensuite then apres aussi also");

    // Such a request only makes sense with the one before it.
    private static readonly PlainSearch Referring = new("dedans il ils elle elles inside it its them they");

    private static readonly PlainSearch Pronouns = new("le la les en lui leur ca cela that this celui ceux");

    private static readonly AssistantTopic[] ClearWithoutAVerb =
    [
        AssistantTopic.Startup, AssistantTopic.Bin, AssistantTopic.FreeSpace, AssistantTopic.SecurityCheck, AssistantTopic.Updates,
        AssistantTopic.Duplicates, AssistantTopic.Components, AssistantTopic.Applications,
    ];

    public static IReadOnlyList<string> Of(string question)
    {
        var parts = new List<Part>();
        var start = 0;
        var link = "";
        foreach (Match? border in Borders().Matches(question).Append(null))
        {
            var end = border?.Index ?? question.Length;
            if (border is not null && IsOnlyAVerb(question[start..end]))
            {
                continue;
            }

            Add(parts, question[start..end], link);
            link = border?.Value ?? "";
            start = end + link.Length;
        }

        return parts.Count < 2 ? [question] : [.. parts.Select(part => part.Text.Trim())];
    }

    // A few words without a verb, as "health of my disks", ask too.
    internal static bool IsARequestToRead(string question)
    {
        var plain = WithoutPoliteness(PlainWords.Of(question));
        return Starts(plain, Commands) || Starts(plain, Questions) || Starts(plain, Articles) || AskedParts.In(question).Count > 0;
    }

    // "Fais-moi après une liste": the request only starts here.
    private static bool IsOnlyAVerb(string text)
    {
        var plain = WithoutPoliteness(PlainWords.Of(text));
        return plain.Split(' ') is [_] or [_, "moi" or "me"] && Starts(plain, Commands);
    }

    private static void Add(List<Part> parts, string text, string link)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var plain = WithoutPoliteness(PlainWords.Of(text));
        var isCommand = Starts(plain, Commands);
        var isOrder = Starts(plain, Orders);
        var isRequest = isCommand || isOrder || Starts(plain, Questions);
        if (parts is not [.., var last])
        {
            parts.Add(new Part(text, isRequest, isOrder));
            return;
        }

        if (last.IsRequest || (QuestionWords.TopicsOf(last.Text).Count > 0 && (link.Contains('?') || Strong.IsIn(PlainWords.Of(link)))))
        {
            if (plain.Length > 0 && StandsAlone(last, text, plain, isRequest, isCommand, isOrder))
            {
                parts.Add(new Part(text, IsRequest: true, isOrder));
                return;
            }

            if (OtherMeasure(last.Text, plain) is { } same)
            {
                parts.Add(new Part(same, IsRequest: true, IsOrder: false));
                return;
            }
        }

        parts[^1] = new Part($"{last.Text}{link}{text}", last.IsRequest || isRequest, last.IsOrder || isOrder);
    }

    private static bool StandsAlone(Part last, string text, string plain, bool isRequest, bool isCommand, bool isOrder)
    {
        var words = plain.Split(' ');
        if (isOrder)
        {
            return words.Length > 1 && !RefersBack(plain, words[^1]);
        }

        var topics = QuestionWords.TopicsOf(text);
        var before = QuestionWords.TopicsOf(last.Text);
        var isNew = topics.Any(topic => !before.Contains(topic))
            || (topics.Contains(AssistantTopic.Components) && !AskedParts.In(text).SequenceEqual(AskedParts.In(last.Text)));
        return isRequest
            ? topics.Count > 0 ? isNew : isCommand && words.Length >= ShortestUnknown && !RefersBack(plain, words[^1])
            : before.Count > 0 && !last.IsOrder && Starts(plain, Articles)
                && !IsSameSheet(last.Text, text)
                && (QuestionWords.IsBeyond(text) || (isNew && topics.All(ClearWithoutAVerb.Contains)));
    }

    // "My processor and my graphics card" is one answer, with both.
    private static bool IsSameSheet(string before, string text) => AskedParts.In(before).Count > 0 && AskedParts.In(text).Count > 0;

    // "Which programs use the most RAM and CPU": the second request only gives its measure.
    private static string? OtherMeasure(string before, string plain)
    {
        var measure = Measures().Match(plain);
        var last = LastMeasure().Match(before);
        return measure.Success && last.Success && QuestionWords.TopicsOf(before) is [AssistantTopic.Memory or AssistantTopic.Processor]
            && IsMemory(measure.Groups["measure"].Value) != IsMemory(last.Value)
                ? $"{before[..last.Index]}{measure.Groups["measure"].Value}{before[(last.Index + last.Length)..]}"
                : null;

        static bool IsMemory(string word) => PlainWords.Of(word) is "ram" or "memoire" or "memory";
    }

    private static bool RefersBack(string plain, string lastWord) => Referring.IsIn(plain) || Pronouns.IsIn(lastWord);

    private static string WithoutPoliteness(string plain)
    {
        while (Polite.StartOf(plain) is > 0 and var length)
        {
            plain = plain[Math.Min(length, plain.Length)..].TrimStart();
        }

        return plain;
    }

    private static bool Starts(string plain, PlainSearch words) => words.StartOf(plain) > 0;

    [GeneratedRegex(@"\s*(?:[?!;,.]+\s*)?\b(?:et|and|puis|ensuite|apr[eè]s|then)\b(?:\s+(?:puis|ensuite|apr[eè]s|aussi|enfin|then|also)\b)*\s+|[?!;\n]+\s*|\.\s+|,\s+", RegexOptions.IgnoreCase)]
    private static partial Regex Borders();

    [GeneratedRegex(@"^(?:(?:de|du|d|la|le|l|the|most|plus) )*(?<measure>ram|memoire|memory|cpu|processeur|processor)$")]
    private static partial Regex Measures();

    [GeneratedRegex(@"\b(?:ram|m[eé]moire|memory|cpu|processeur|processor)\b(?=\W*$)", RegexOptions.IgnoreCase)]
    private static partial Regex LastMeasure();

    private sealed record Part(string Text, bool IsRequest, bool IsOrder);
}
