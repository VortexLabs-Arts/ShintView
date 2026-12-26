using System.Globalization;
using System.Text;
using ShintView.Core.Programs;

namespace ShintView.Core.Assistant;

public sealed class SubjectNumbers
{
    private const int First = 101;
    private const int LongestName = 60;
    private const int MostNamed = 8;
    private const int MostGreedy = 5;
    private const int ShortestWord = 3;

    private readonly Dictionary<int, AiSubject> _given = [];
    private int _next = First;

    public IReadOnlyList<(int Number, AiSubject Subject)> Give(AiQuestion question)
    {
        _given.Clear();
        foreach (var subject in Pick(question))
        {
            _given[_next++] = subject;
        }

        return [.. _given.Select(pair => (pair.Key, pair.Value))];
    }

    public AiSubject? Find(int number) => _given.GetValueOrDefault(number);

    public static string Clean(string name) => PlainName.Of(name, LongestName).Replace('"', '\'');

    private static IEnumerable<AiSubject> Pick(AiQuestion question)
    {
        var asked = WordsOf(question.Text);
        var named = question.Subjects
            .Select(subject => (Subject: subject, Score: WordsOf(subject.Name).Count(word => asked.Any(other => IsSame(word, other)))))
            .Where(scored => scored.Score > 0)
            .OrderByDescending(scored => scored.Score)
            .ThenBy(scored => scored.Subject.Name.Length)
            .Take(MostNamed)
            .Select(scored => scored.Subject);
        var greedy = question.Subjects.Where(subject => subject.Memory > 0).OrderByDescending(subject => subject.Memory).Take(MostGreedy);
        return named.Concat(greedy).Distinct();
    }

    private static string[] WordsOf(string text) =>
    [
        .. new string([.. PlainName.Of(text, int.MaxValue).Normalize(NormalizationForm.FormD)
            .Where(letter => CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark)
            .Select(letter => char.IsLetterOrDigit(letter) ? char.ToLowerInvariant(letter) : ' ')])
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(word => word.Length >= ShortestWord),
    ];

    private static bool IsSame(string word, string other) =>
        word == other || (Math.Min(word.Length, other.Length) >= 5 && (word.StartsWith(other, StringComparison.Ordinal) || other.StartsWith(word, StringComparison.Ordinal)));
}
