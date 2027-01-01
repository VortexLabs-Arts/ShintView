using System.Buffers;
using ShintView.Core.Programs;

namespace ShintView.Core.Assistant;

public static class ProgramNames
{
    private const int ShortestWord = 3;
    private const int ShortestStart = 5;
    private const int LongestInitials = 3;

    // Alone, these words never name a program.
    private static readonly HashSet<string> Ordinary = SetOf(
        """
        windows microsoft google adobe apple nvidia intel amd logitech amazon samsung hewlett packard games game jeux jeu
        program programs programme programmes application applications app apps logiciel logiciels software tool tools outil outils
        photo photos image images picture pictures video videos film films music musique movie movies mail mails note notes message messages
        file files fichier fichiers folder folders dossier dossiers document documents download downloads telechargement telechargements
        memory memoire ram cpu processor processeur disk disque drive space place compression system systeme computer ordinateur laptop portable
        service services host helper client server desktop bureau update updates updater installer launcher player manager center control panel
        settings time people person weather secure security element elements everything store home family phone start stop open close free full
        basic express premium internet network web online cloud the and for with from this that are you can not now right mine our your have has
        what which how much many does use uses used using take takes taking eat eats
        quel quelle quels quelles combien prend prends prennent utilise utilisent consomme consomment bouffe mange pour avec dans sur est sont une
        des les mon mes ton son ses qui que quoi pas plus moins tout tous toute trop beaucoup fait faire cette font
        process processes processus task tasks tache taches driver drivers device devices local console audio search hote host user mode session
        fenetre fenetres pilote pilotes appareil appareils
        """);

    // These words name a program only when it is found on this PC.
    private static readonly HashSet<string> Unsure = SetOf(
        """
        registry unity node java opera edge project origin resolve reaper messenger publisher affinity widgets explorer narrator magnify consent
        cursor python notion history link visual studio live tray core view visio paint maps clock calculator camera sound recorder signal code arc
        agent chat calc word claude figma photoshop
        """);

    private const string PartsOfWindows = @":\Windows\";

    private static readonly string[] Exceptions =
        ["other than", "except", "besides", "apart from", "without", "a part", "sauf", "hormis", "en dehors", "autre que", "autres que", "sans compter"];

    private static readonly SearchValues<char> Digits = SearchValues.Create("0123456789");

    private static readonly (string Name, string File)[] Library =
    [
        ("word", "winword.exe"),
        ("powerpoint", "powerpnt.exe"),
        ("edge", "msedge.exe"),
        ("photoshop", "photoshop.exe"),
        ("premiere pro", "adobe premiere pro.exe"),
        ("after effects", "afterfx.exe"),
        ("epic games", "epicgameslauncher.exe"),
        .. ProgramLibrary.Shared.Programs.SelectMany(program => program.Files)
            .Select(file => (Name: PlainWords.Of(Path.GetFileNameWithoutExtension(file)), File: file))
            .Where(program => program.Name.Split(' ').Any(IsTelling))
            .OrderByDescending(program => program.Name.Length),
    ];

    public static string[] WordsOf(string text) => [.. PlainWords.Split(text).Where(word => word.Length >= ShortestWord)];

    public static string[] TellingWordsOf(string text) => [.. WordsOf(text).Where(word => !Ordinary.Contains(word))];

    public static bool IsSame(string word, string other) => word == other || (Math.Min(word.Length, other.Length) >= ShortestStart
        && (word.StartsWith(other, StringComparison.Ordinal) || other.StartsWith(word, StringComparison.Ordinal)));

    public static bool IsSameName(AiSubject subject, AiSubject other) =>
        string.Equals(subject.Name, other.Name, StringComparison.OrdinalIgnoreCase);

    // Several programs come back only when the same words name them all: nothing tells them apart.
    public static IReadOnlyList<AiSubject> NamedIn(string question, IReadOnlyList<AiSubject> subjects)
    {
        var words = PlainWords.Of(question);
        var asked = TellingWordsOf(question);
        var named = subjects
            .Select(subject => (Subject: subject, Words: asked.Where(word => WordsOf(subject.Name).Any(other => IsShortFor(word, other))).ToHashSet()))
            .Where(found => found.Words.Count > 0 && !IsCutShort(question, found.Subject.Name) && IsNamedEnough(found.Subject, found.Words))
            .ToArray();
        if (named.Length == 0 || HasException(words))
        {
            return [];
        }

        var most = named.Max(found => found.Words.Count);
        var best = named.Where(found => found.Words.Count == most).ToArray();
        if (!best.All(found => found.Words.SetEquals(best[0].Words)))
        {
            return [];
        }

        AiSubject[] exact = [.. best.Select(found => found.Subject).Where(subject => PlainWords.Contains(words, PlainWords.Of(subject.Name)))];
        return exact.Length > 0 ? exact : [.. best.Select(found => found.Subject)];
    }

    public static (string Name, string File)? KnownIn(string question)
    {
        var words = PlainWords.Of(question);
        (string Name, string File)[] found = [.. Library
            .Where(program => PlainWords.Contains(words, program.Name) && !IsCutShort(question, Path.GetFileNameWithoutExtension(program.File)))
            .DistinctBy(program => program.Name)];
        return !HasException(words) && found.Where(program => !found.Any(other => other != program && PlainWords.Contains(other.Name, program.Name))).ToArray() is [var (name, file)]
            ? (Shown(IsCutShort(question, name) ? Path.GetFileNameWithoutExtension(file) : name), file)
            : null;
    }

    private static string Shown(string name) => name.Length <= LongestInitials ? name.ToUpperInvariant() : $"{char.ToUpperInvariant(name[0])}{name[1..]}";

    // "Notepad++" is not "Notepad".
    private static bool IsCutShort(string question, string name) =>
        question.Contains($"{name}++", StringComparison.OrdinalIgnoreCase) || question.Contains($"{name}#", StringComparison.OrdinalIgnoreCase);

    // Windows runs dozens of parts with ordinary names: one word in common is not enough.
    private static bool IsNamedEnough(AiSubject subject, HashSet<string> asked) =>
        subject.ProgramId?.IndexOf(PartsOfWindows, StringComparison.OrdinalIgnoreCase) != 1 || TellingWordsOf(subject.Name).All(asked.Contains);

    private static HashSet<string> SetOf(string words) => [.. words.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)];

    private static bool HasException(string words) => Exceptions.Any(exception => PlainWords.Contains(words, exception));

    private static bool IsShortFor(string word, string other) =>
        word == other || (word.Length >= ShortestStart && other.StartsWith(word, StringComparison.Ordinal));

    private static bool IsTelling(string word) =>
        word.Length >= ShortestWord && word.AsSpan().IndexOfAny(Digits) < 0 && !Ordinary.Contains(word) && !Unsure.Contains(word);
}
