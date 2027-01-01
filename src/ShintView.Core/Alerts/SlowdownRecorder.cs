using ShintView.Core.Measures;

namespace ShintView.Core.Alerts;

public sealed class SlowdownRecorder
{
    private const int KeptPrograms = 3;
    private const int KeptSlowdowns = 50;
    private static readonly TimeSpan Kept = TimeSpan.FromHours(1);
    private static readonly TimeSpan LongestGap = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan SameSlowdown = TimeSpan.FromMinutes(1);
    private static readonly Measure[] Slowing = [Measure.Processor, Measure.Memory];

    private readonly List<Episode> _episodes = [];
    private DateTime _since;
    private DateTime _last;

    public RecentPast Past => new(_since, [.. _episodes.Select(episode => episode.ToSlowdown())]);

    public void Add(DateTime now, Verdict verdict, IReadOnlyList<ProgramUsage> programs)
    {
        if (now - _last > LongestGap || now < _last)
        {
            _since = now;
            _episodes.ForEach(episode => episode.IsOngoing = false);
        }

        _last = now;
        _episodes.RemoveAll(episode => now - episode.End > Kept || episode.End > now);
        foreach (var measure in Slowing)
        {
            var diagnosis = verdict.All.FirstOrDefault(found => found.Cause == measure && found.Level >= AlertLevel.High);
            var episode = _episodes.FindLast(other => other.Cause == measure);
            if (diagnosis is null)
            {
                episode?.IsOngoing = false;
                continue;
            }

            if (episode is null || now - episode.End > SameSlowdown)
            {
                episode = new Episode(measure, now - diagnosis.Duration);
                _episodes.Add(episode);
            }

            episode.Extend(now, diagnosis.Level, programs);
        }

        _episodes.RemoveRange(0, Math.Max(0, _episodes.Count - KeptSlowdowns));
    }

    private sealed class Episode(Measure cause, DateTime start)
    {
        private readonly Dictionary<string, double> _use = [];
        private IReadOnlyList<ProgramUsage>? _lastRead;
        private AlertLevel _level;

        public Measure Cause => cause;

        public DateTime End { get; private set; }

        public bool IsOngoing { get; set; }

        public void Extend(DateTime now, AlertLevel level, IReadOnlyList<ProgramUsage> programs)
        {
            End = now;
            IsOngoing = true;
            _level = level > _level ? level : _level;
            if (ReferenceEquals(programs, _lastRead))
            {
                return;
            }

            _lastRead = programs;
            foreach (var program in ProgramRanking.Greediest(programs, cause, KeptPrograms))
            {
                _use[program.Name] = _use.GetValueOrDefault(program.Name)
                    + (cause == Measure.Processor ? program.ProcessorPercent : program.MemoryBytes);
            }
        }

        public Slowdown ToSlowdown() => new(
            start, End - start, cause, _level, [.. _use.OrderByDescending(use => use.Value).Take(KeptPrograms).Select(use => use.Key)])
        {
            IsOngoing = IsOngoing,
        };
    }
}
