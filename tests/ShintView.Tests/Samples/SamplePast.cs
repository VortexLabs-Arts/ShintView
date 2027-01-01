using ShintView.Core.Alerts;
using ShintView.Core.Measures;
using ShintView.Core.Past;
using ShintView.Core.Services;

namespace ShintView.Tests.Samples;

public sealed class SampleInventory : IPcInventory
{
    public PcInventory Now { get; set; } = new(
        [
            new("Blender", "4.3.2", new DateOnly(2026, 2, 21)),
            new("Discord", "1.0.9180"),
            new("Firefox", "135.0"),
        ],
        [new("Realtek Audio", "6.0.9700.1")],
        [new("Steam")]);

    public List<PcChange> Updates { get; } =
        [new(new DateTime(2026, 2, 27, 21, 14, 0), ChangeKind.WindowsUpdate, ChangeAction.Added, "2026-02 Cumulative Update (KB5050123)")];

    public List<DateTime> Asked { get; } = [];

    public TaskCompletionSource? Pending { get; set; }

    public async Task<PcInventory> ReadAsync()
    {
        await (Pending?.Task ?? Task.CompletedTask);
        return Now;
    }

    public Task<IReadOnlyList<PcChange>> FindUpdatesAsync(DateTime since)
    {
        Asked.Add(since);
        return Task.FromResult<IReadOnlyList<PcChange>>([.. Updates.Where(update => update.Time >= since)]);
    }
}

public static class SamplePast
{
    public static readonly DateTime Now = new(2026, 3, 2, 18, 5, 0, DateTimeKind.Local);

    /// <summary>A PC seen on the last day of February, then again on the second of March.</summary>
    public static ChangeMemory Memory
    {
        get
        {
            var inventory = new SampleInventory();
            var first = ChangeFinder.Look(null, inventory.Now, inventory.Updates, Now.AddDays(-3));
            first = ChangeFinder.Look(first, first.Seen, [], Now.AddDays(-1).AddHours(-9));
            var second = ChangeFinder.Look(
                first,
                inventory.Now with
                {
                    Applications = [new("Blender", "4.3.2"), new("Discord", "1.0.9180"), new("Firefox", "136.0"), new("OBS Studio", "31.0.1")],
                    Startup = [new("Steam"), new("OBS Studio")],
                },
                [],
                Now.AddDays(-1).AddHours(-2));
            second = ChangeFinder.Look(second, second.Seen, [], Now.AddHours(-8));
            return ChangeFinder.Look(
                second,
                second.Seen with
                {
                    Applications = [new("Blender", "4.3.2"), new("Firefox", "136.0"), new("OBS Studio", "31.0.1")],
                    Drivers = [new("Realtek Audio", "6.0.9812.1")],
                },
                [],
                Now.AddHours(-1));
        }
    }

    public static IReadOnlyList<Slowdown> Slowdowns { get; } =
    [
        new(Now.AddDays(-4).AddHours(-3), TimeSpan.FromMinutes(3), Measure.Processor, AlertLevel.High, ["Steam", "Discord", "Google Chrome"]) { TopShare = 0.31 },
        new(Now.AddDays(-1).AddMinutes(-5), TimeSpan.FromMinutes(12), Measure.Memory, AlertLevel.Critical, ["Google Chrome", "Discord", "Steam"]) { TopShare = 0.78 },
        new(Now.AddHours(-2), TimeSpan.FromMinutes(6), Measure.Processor, AlertLevel.High, ["HandBrake", "Google Chrome", "Discord"]) { TopShare = 0.62 },
    ];

    public static PastFile<T> NewFile<T>(System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type)
        where T : class => new(Path.Combine(Path.GetTempPath(), $"shintview-{Guid.NewGuid():N}", "past.json"), type);
}
