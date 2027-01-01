using System.Text.RegularExpressions;

namespace ShintView.Core.Past;

public static partial class ChangeFinder
{
    public const int KeptDays = 90;
    private const int MostChanges = 2000;

    /// <summary>Compares the PC with the last look. The first look only keeps what Windows itself dates.</summary>
    public static ChangeMemory Look(ChangeMemory? past, PcInventory now, IEnumerable<PcChange> updates, DateTime time)
    {
        var seen = new PcInventory(
            Known(past?.Seen.Applications, now.Applications), Known(past?.Seen.Drivers, now.Drivers), Known(past?.Seen.Startup, now.Startup));
        var found = new[]
        {
            past?.Changes ?? [],
            past?.Seen.Applications is { } applications
                ? Compare(ChangeKind.Application, applications, seen.Applications!, past.SeenAt, time)
                : Dated(seen.Applications, time),
            Compare(ChangeKind.Driver, past?.Seen.Drivers, seen.Drivers, past?.SeenAt, time),
            Compare(ChangeKind.Startup, past?.Seen.Startup, seen.Startup, past?.SeenAt, time).Where(change => change.Action == ChangeAction.Added),
            updates,
        };
        var oldest = time.Date.AddDays(-KeptDays);
        return new ChangeMemory(seen, time, [
            .. found.SelectMany(changes => changes)
                .Where(change => change.Time >= oldest && change.Time < time.Date.AddDays(1) && !(change.Time <= past?.ErasedAt))
                .DistinctBy(change => (change.Kind, change.Action, change.Name, change.Time.Date, change.NewVersion))
                .OrderByDescending(change => change.Time)
                .Take(MostChanges),
        ])
        {
            ErasedAt = past?.ErasedAt,
        };
    }

    /// <summary>What surely changed in the day before this moment, the latest first. Nothing says that it is the cause.</summary>
    public static IReadOnlyList<PcChange> JustBefore(IEnumerable<PcChange> changes, DateTime moment) =>
    [
        .. changes.Where(change => change.IsDayOnly
            ? change.Time.Date == moment.Date.AddDays(-1)
            : change.Time <= moment && (change.NotBefore ?? change.Time) >= moment.AddDays(-1)),
    ];

    public static ChangeMemory Erase(ChangeMemory past, DateTime time) => past with { Changes = [], ErasedAt = time };

    // A list that suddenly has nothing left was not read well: nobody removes everything at once.
    private static IReadOnlyList<InstalledItem>? Known(IReadOnlyList<InstalledItem>? before, IReadOnlyList<InstalledItem>? now) =>
        now is null || (now.Count == 0 && before?.Count > 1) ? before : now;

    private static IEnumerable<PcChange> Dated(IReadOnlyList<InstalledItem>? applications, DateTime time) =>
        from application in applications ?? []
        let day = application.Installed
        where day is not null
        select new PcChange(day.Value.ToDateTime(default, time.Kind), ChangeKind.Application, ChangeAction.AddedOrUpdated, application.Name)
        {
            NewVersion = VersionOf(application),
            IsDayOnly = true,
        };

    private static IEnumerable<PcChange> Compare(
        ChangeKind kind, IReadOnlyList<InstalledItem>? before, IReadOnlyList<InstalledItem>? now, DateTime? seenAt, DateTime time)
    {
        if (before is null || now is null || ReferenceEquals(before, now))
        {
            yield break;
        }

        var old = before.ToLookup(NameOf, StringComparer.OrdinalIgnoreCase);
        var current = now.ToLookup(NameOf, StringComparer.OrdinalIgnoreCase);
        foreach (var name in old.Select(group => group.Key).Union(current.Select(group => group.Key), StringComparer.OrdinalIgnoreCase))
        {
            var gone = old[name].ExceptBy(current[name].Select(Identity), Identity).LastOrDefault();
            var come = current[name].ExceptBy(old[name].Select(Identity), Identity).LastOrDefault();
            if ((come ?? gone) is not { } item)
            {
                continue;
            }

            var change = new PcChange(
                time, kind, gone is null ? ChangeAction.Added : come is null ? ChangeAction.Removed : ChangeAction.Updated, item.Name)
            {
                OldVersion = gone is null ? null : VersionOf(gone),
                NewVersion = come is null ? null : VersionOf(come),
                NotBefore = seenAt?.Date < time.Date ? seenAt : null,
            };
            yield return come?.Installed is { } day && day < DateOnly.FromDateTime(time) && day >= DateOnly.FromDateTime(seenAt ?? time)
                ? change with { Time = day.ToDateTime(default, time.Kind), NotBefore = null, IsDayOnly = true }
                : change;
        }
    }

    private static (string Name, string Version) Identity(InstalledItem item) => (item.Name, item.Version);

    private static string? VersionOf(InstalledItem item) => item.Version.Length > 0 ? item.Version : null;

    // "Python 3.13.1 (64-bit)" replaces "Python 3.13.0 (64-bit)": the same application, with its version in its name.
    private static string NameOf(InstalledItem item) => VersionInName().Replace(item.Name, "");

    [GeneratedRegex(@"\d+(\.\d+)+", RegexOptions.CultureInvariant)]
    private static partial Regex VersionInName();
}
