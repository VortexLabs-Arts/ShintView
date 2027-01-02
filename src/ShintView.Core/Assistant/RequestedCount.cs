using System.Globalization;
using ShintView.Core.Programs;

namespace ShintView.Core.Assistant;

/// <summary>The number of results written in a question, in digits or in words: "les 2 programmes", "top five".</summary>
public static class RequestedCount
{
    public const int Most = 20;
    private const int Ten = 10;
    private const int LongestDigits = 3;
    private const int WordsBeforeThing = 4;

    private static readonly Dictionary<string, int> Numbers = new()
    {
        ["deux"] = 2, ["trois"] = 3, ["quatre"] = 4, ["cinq"] = 5, ["six"] = 6, ["sept"] = 7, ["huit"] = 8, ["neuf"] = 9, ["dix"] = 10,
        ["onze"] = 11, ["douze"] = 12, ["treize"] = 13, ["quatorze"] = 14, ["quinze"] = 15, ["seize"] = 16, ["vingt"] = 20, ["trente"] = 30,
        ["cinquante"] = 50, ["cent"] = 100, ["dizaine"] = 10, ["douzaine"] = 12, ["quinzaine"] = 15, ["vingtaine"] = 20, ["trentaine"] = 30,
        ["seul"] = 1, ["seule"] = 1,
        ["one"] = 1, ["single"] = 1, ["two"] = 2, ["couple"] = 2, ["three"] = 3, ["four"] = 4, ["five"] = 5, ["seven"] = 7, ["eight"] = 8,
        ["nine"] = 9, ["ten"] = 10, ["eleven"] = 11, ["twelve"] = 12, ["dozen"] = 12, ["thirteen"] = 13, ["fourteen"] = 14, ["fifteen"] = 15,
        ["sixteen"] = 16, ["seventeen"] = 17, ["eighteen"] = 18, ["nineteen"] = 19, ["twenty"] = 20, ["thirty"] = 30, ["fifty"] = 50, ["hundred"] = 100,
    };

    private static readonly HashSet<string> Things = SetOf(
        """
        programme programmes program programs logiciel logiciels software app apps appli applis application applications processus process processes
        fichier fichiers file files video videos film films movie movies photo photos image images picture pictures archive archives document documents
        doublon doublons duplicate duplicates dossier dossiers folder folders jeu jeux game games element elements item items truc trucs chose choses
        thing things resultat resultats result results gourmand gourmands gourmandes hog hogs
        """);

    private static readonly HashSet<string> Ranks = SetOf(
        """
        plus premier premiers premiere premieres dernier derniers dernieres gros grosses grands grandes principaux principales
        biggest largest heaviest greediest hungriest most top first last main worst
        """);

    private static readonly HashSet<string> Between = SetOf(
        """
        de des d of my the mes vos vieux vieilles anciens anciennes autres petits petites lourds lourdes ouverts big old open running other memory
        ram cpu processor disk zip
        """);

    private static readonly HashSet<string> Openings = SetOf(
        """
        les mes vos ces nos the my your these top premiers first quels quelles which what donne montre liste cite affiche trouve cherche voir
        show list give find name see me moi en a
        """);

    private static readonly HashSet<string> Alone = SetOf("top en me moi");

    private static readonly HashSet<string> Names = SetOf("windows gate version");

    public static int? In(string question)
    {
        var words = PlainWords.Split(question);
        for (var place = 0; place < words.Length; place++)
        {
            if (Read(words, place) is var (number, next) && number > 0 && IsACount(words, place, next))
            {
                return number;
            }
        }

        return null;
    }

    private static (int Number, int Next)? Read(string[] words, int place)
    {
        var word = words[place];
        var isGlued = word.StartsWith("top", StringComparison.Ordinal) && word.Length > "top".Length;
        var digits = isGlued ? word["top".Length..] : word;
        if (digits.Length <= LongestDigits && int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var written))
        {
            return (written, place + 1);
        }

        if (!Numbers.TryGetValue(word, out var number))
        {
            return null;
        }

        return number == Ten && place + 1 < words.Length && Numbers.TryGetValue(words[place + 1], out var unit) && unit is > 6 and < Ten
            ? (Ten + unit, place + 2)
            : (number, place + 1);
    }

    private static bool IsACount(string[] words, int place, int next)
    {
        var before = place > 0 ? words[place - 1] : null;
        if ((before is not null && (Names.Contains(before) || IsDigits(before))) || (next < words.Length && IsDigits(words[next])))
        {
            return false;
        }

        if (next == words.Length)
        {
            return words[place].StartsWith("top", StringComparison.Ordinal) || (before is not null && Alone.Contains(before));
        }

        if (before == "top" || words[place].StartsWith("top", StringComparison.Ordinal) || (Ranks.Contains(words[next]) && (before is null || Openings.Contains(before))))
        {
            return true;
        }

        foreach (var word in words.Skip(next).Take(WordsBeforeThing))
        {
            if (Things.Contains(word))
            {
                return true;
            }

            if (!Ranks.Contains(word) && !Between.Contains(word))
            {
                return false;
            }
        }

        return false;
    }

    // "1 204 512" and "3,5" are one number each, not a count.
    private static bool IsDigits(string word) => word.All(char.IsAsciiDigit);

    private static HashSet<string> SetOf(string words) => [.. words.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)];
}
