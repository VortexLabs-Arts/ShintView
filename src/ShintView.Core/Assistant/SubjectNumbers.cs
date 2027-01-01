using ShintView.Core.Programs;

namespace ShintView.Core.Assistant;

public sealed class SubjectNumbers
{
    private const int First = 101;
    private const int LongestName = 60;
    private const int MostNamed = 8;
    private const int MostGreedy = 5;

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
        var asked = ProgramNames.WordsOf(question.Text);
        var named = question.Subjects
            .Select(subject => (Subject: subject, Score: ProgramNames.WordsOf(subject.Name).Count(word => asked.Any(other => ProgramNames.IsSame(word, other)))))
            .Where(scored => scored.Score > 0)
            .OrderByDescending(scored => scored.Score)
            .ThenBy(scored => scored.Subject.Name.Length)
            .Take(MostNamed)
            .Select(scored => scored.Subject);
        var greedy = question.Subjects.Where(subject => subject.Memory > 0).OrderByDescending(subject => subject.Memory).Take(MostGreedy);
        return named.Concat(greedy).Distinct();
    }
}
