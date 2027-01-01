using ShintView.Core.Measures;
using ShintView.Core.Past;

namespace ShintView.Core.Alerts;

public sealed class SlowdownRecorder
{
    private const int KeptPrograms = 3;
    private const int KeptSlowdowns = 50;
    private const int MostHistory = 500;
    private static readonly TimeSpan Kept = TimeSpan.FromHours(1);
    private static readonly TimeSpan LongestGap = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan SameSlowdown = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan NewsPace = TimeSpan.FromMinutes(5);
    private static readonly Measure[] Slowing = [Measure.Processor, Measure.Memory];

    private readonly List<Episode> _episodes = [];
    private readonly List<Slowdown> _older = [];
    private DateTime _since;
    private DateTime _last;
    private DateTime _erased;

    public RecentPast Past => new(_since, [.. _episodes.Select(episode => episode.ToSlowdown())]);

    /// <summary>Every slowdown still kept, the oldest first.</summary>
    public IReadOnlyList<Slowdown> History => [.. _older, .. Past.Slowdowns];

    public void Restore(IEnumerable<Slowdown> history, DateTime now)
    {
        _older.InsertRange(0, history.Where(slowdown => slowdown.Start <= now).Select(slowdown => slowdown with { IsOngoing = false }));
        Tidy(now);
    }

    public void Erase(DateTime now)
    {
        _older.Clear();
        _episodes.Clear();
        _erased = now;
    }

    /// <summary>Whether the history is worth writing again: a slowdown starts, ends, or has lasted a few minutes more.</summary>
    public bool Add(DateTime now, Verdict verdict, IReadOnlyList<ProgramUsage> programs, long memoryTotal)
    {
        if (now - _last > LongestGap || now < _last)
        {
            _since = now;
            _episodes.ForEach(episode => episode.IsOngoing = false);
        }

        _last = now;
        _older.AddRange(_episodes.Where(episode => now - episode.End > Kept).Select(episode => episode.ToSlowdown()));
        _episodes.RemoveAll(episode => now - episode.End > Kept || episode.End > now);
        var hasNews = false;
        foreach (var measure in Slowing)
        {
            var diagnosis = verdict.All.FirstOrDefault(found => found.Cause == measure && found.Level >= AlertLevel.High);
            var episode = _episodes.FindLast(other => other.Cause == measure);
            if (diagnosis is null)
            {
                hasNews |= episode?.IsOngoing == true;
                episode?.IsOngoing = false;
                continue;
            }

            if (episode is null || now - episode.End > SameSlowdown)
            {
                var start = now - diagnosis.Duration;
                episode = new Episode(measure, start > _erased ? start : _erased);
                _episodes.Add(episode);
            }

            hasNews |= episode.Extend(now, diagnosis.Level, programs, memoryTotal);
        }

        if (hasNews)
        {
            Tidy(now);
        }

        return hasNews;
    }

    private void Tidy(DateTime now)
    {
        var tooMany = Math.Max(0, _episodes.Count - KeptSlowdowns);
        _older.AddRange(_episodes.Take(tooMany).Select(episode => episode.ToSlowdown()));
        _episodes.RemoveRange(0, tooMany);
        _older.RemoveAll(slowdown => slowdown.Start < now.Date.AddDays(-ChangeFinder.KeptDays));
        _older.RemoveRange(0, Math.Max(0, _older.Count - MostHistory));
    }

    private sealed class Episode(Measure cause, DateTime start)
    {
        private readonly Dictionary<string, double> _use = [];
        private IReadOnlyList<ProgramUsage>? _lastRead;
        private AlertLevel _level;
        private DateTime _nextNews;
        private int _reads;

        public Measure Cause => cause;

        public DateTime End { get; private set; }

        public bool IsOngoing { get; set; }

        public bool Extend(DateTime now, AlertLevel level, IReadOnlyList<ProgramUsage> programs, long memoryTotal)
        {
            var isNews = !IsOngoing || now >= _nextNews;
            _nextNews = isNews ? now + NewsPace : _nextNews;
            End = now;
            IsOngoing = true;
            _level = level > _level ? level : _level;
            if (ReferenceEquals(programs, _lastRead))
            {
                return isNews;
            }

            _lastRead = programs;
            _reads += programs.Count > 0 ? 1 : 0;
            foreach (var program in ProgramRanking.Greediest(programs, cause, KeptPrograms))
            {
                _use[program.Name] = _use.GetValueOrDefault(program.Name)
                    + (cause == Measure.Processor ? program.ProcessorPercent / 100 : (double)program.MemoryBytes / Math.Max(1, memoryTotal));
            }

            return isNews;
        }

        public Slowdown ToSlowdown()
        {
            var greediest = _use.OrderByDescending(use => use.Value).Take(KeptPrograms).ToArray();
            return new Slowdown(start, End - start, cause, _level, [.. greediest.Select(use => use.Key)])
            {
                IsOngoing = IsOngoing,
                TopShare = greediest.Length > 0 ? greediest[0].Value / _reads : 0,
            };
        }
    }
}
