using ShintView.Core.Alerts;
using ShintView.Core.Measures;

namespace ShintView.Tests.Samples;

public sealed record SampleState(string Name, SystemSnapshot Snapshot, Verdict Verdict, IReadOnlyList<ProgramUsage> Programs);

public static class SamplePc
{
    private const long Megabyte = 1L << 20;
    private const long Gigabyte = 1L << 30;

    public static DateTime Now { get; } = new(2026, 3, 14, 15, 42, 0);

    public static SampleState Calm { get; } = new(
        "vert",
        Snapshot(processor: 12, memoryUsed: 7.1, graphics: 4, diskUsed: 212),
        Verdict.Fine,
        Programs(browserMemory: 1480, encoderProcessor: 0));

    public static SampleState Watch { get; } = new(
        "jaune",
        Snapshot(processor: 9, memoryUsed: 7.6, graphics: 3, diskUsed: 395),
        Verdict.Of(new Diagnosis(AlertLevel.Watch, Measure.Disk, "disk.watch")),
        Programs(browserMemory: 1640, encoderProcessor: 0));

    public static SampleState High { get; } = new(
        "orange",
        Snapshot(processor: 34, memoryUsed: 13.5, graphics: 11, diskUsed: 212),
        Verdict.Of(new Diagnosis(
            AlertLevel.High, Measure.Memory, "memory.high.browser", Programs(browserMemory: 6350, encoderProcessor: 0)[0])),
        Programs(browserMemory: 6350, encoderProcessor: 0));

    public static SampleState Critical { get; } = new(
        "rouge",
        Snapshot(processor: 99, memoryUsed: 9.4, graphics: null, diskUsed: 212),
        Verdict.Of(new Diagnosis(
            AlertLevel.Critical,
            Measure.Processor,
            "processor.critical.program",
            Programs(browserMemory: 1480, encoderProcessor: 91)[^1],
            TimeSpan.FromMinutes(12))),
        Programs(browserMemory: 1480, encoderProcessor: 91));

    public static SampleState WithAi { get; } = Calm with
    {
        Name = "avec-ia",
        Snapshot = Calm.Snapshot with { MemoryUsed = (long)(12.1 * Gigabyte) },
        Programs = [.. Calm.Programs, Program("ollama.exe", "Ollama", ("Ollama", 6.2, 4920, 0))],
    };

    public static SampleState Weak { get; } = Calm with
    {
        Name = "petit-pc",
        Snapshot = Calm.Snapshot with { MemoryUsed = (long)(2.6 * Gigabyte), MemoryTotal = 4 * Gigabyte },
    };

    public static RecentPast Quiet { get; } = new(Now.AddHours(-3), []);

    public static RecentPast JustOpened { get; } = new(Now.AddMinutes(-12), []);

    public static RecentPast PastOf(SampleState state) => state == Critical
        ? new(Now.AddHours(-3),
        [
            new(Now.AddMinutes(-12), TimeSpan.FromMinutes(12), Measure.Processor, AlertLevel.Critical, ["HandBrake", "Google Chrome", "Steam"]) { IsOngoing = true },
            new(Now.AddMinutes(-39), TimeSpan.FromMinutes(3), Measure.Memory, AlertLevel.High, ["Google Chrome", "HandBrake", "Steam"]),
        ])
        : state == High
            ? new(Now.AddHours(-3), [new(Now.AddMinutes(-41), TimeSpan.FromMinutes(3), Measure.Processor, AlertLevel.High, ["Google Chrome", "Discord", "Steam"])])
            : Quiet;

    public static IReadOnlyList<SampleState> States { get; } = [Calm, Watch, High, Critical];

    public static IReadOnlyList<SystemSnapshot> LastHour(SampleState state)
    {
        const int seconds = 3600;
        var random = new Random(7);
        var last = state.Snapshot;
        var points = new SystemSnapshot[seconds];
        double processor = 0;
        double memory = 0;
        for (var index = 0; index < seconds; index++)
        {
            var progress = index / (seconds - 1.0);
            processor = (processor * 0.86) + ((random.NextDouble() - 0.5) * 9);
            memory = (memory * 0.99) + ((random.NextDouble() - 0.5) * 0.3);
            var isBusy = state == Critical && progress > 0.78;
            var burst = progress is > 0.31 and < 0.36 ? 38 : 0;
            var baseProcessor = isBusy ? 99.4 : state == Critical ? 22 : last.ProcessorPercent;
            var memoryStart = last.MemoryUsed * 0.62;
            var climb = 1 / (1 + Math.Exp(-14 * (progress - 0.68)));
            points[index] = last with
            {
                Time = Now.AddSeconds(index - seconds + 1),
                ProcessorPercent = Math.Clamp(baseProcessor + burst + (isBusy ? processor * 0.08 : processor), 1, 100),
                MemoryUsed = (long)(memoryStart + ((last.MemoryUsed - memoryStart) * climb) + (memory * 0.01 * last.MemoryTotal)),
                GraphicsPercent = last.GraphicsPercent is { } graphics
                    ? Math.Clamp(graphics + (burst * 0.7) + (processor * 0.4), 0, 100)
                    : null,
            };
        }

        points[^1] = last with { Time = Now };
        return points;
    }

    private static SystemSnapshot Snapshot(double processor, double memoryUsed, double? graphics, long diskUsed) => new(
        Now,
        processor,
        (long)(memoryUsed * Gigabyte),
        16 * Gigabyte,
        graphics,
        "C:",
        diskUsed * Gigabyte,
        476 * Gigabyte);

    private static ProgramUsage[] Programs(int browserMemory, double encoderProcessor)
    {
        List<ProgramUsage> programs =
        [
            Program("chrome", "Google Chrome",
                ("Browser", 2.1, browserMemory * 0.22, 0.4),
                ("Tab: Video", 3.8, browserMemory * 0.31, 0.1),
                ("Tab: Mail", 0.3, browserMemory * 0.19, 0),
                ("Tab: Maps", 0.6, browserMemory * 0.17, 0),
                ("Graphics", 1.4, browserMemory * 0.11, 0)),
            Program("discord", "Discord", ("Discord", 0.8, 214, 0), ("Discord voice", 0.4, 178, 0)),
            Program("steam", "Steam", ("Steam", 0.4, 96, 11.2), ("Steam web helper", 0.7, 402, 0)),
            Program("spotify", "Spotify", ("Spotify", 0.6, 284, 0.1)),
            Program("word", "Microsoft Word", ("Microsoft Word", 0.2, 192, 0)),
            Program("onedrive", "Microsoft OneDrive", ("Microsoft OneDrive", 0.1, 88, 0.3)),
            Program("photos", "Photos", ("Photos", 0, 143, 0)),
            Program("notepad", "Notepad", ("Notepad", 0, 24, 0)),
            Program("astrohelper", "AstroHelper", ("AstroHelper", 0, 61, 0)),
            Program("defender", "Antimalware Service Executable", ProgramLock.Windows, ("MsMpEng", 0.9, 226, 1.6)),
            Program("dwm", "Desktop Window Manager", ProgramLock.Windows, ("dwm", 1.1, 118, 0)),
            Program("explorer", "Windows Explorer", ProgramLock.Windows, ("explorer", 0.4, 132, 0)),
            Program("shintview", "ShintView", ProgramLock.ShintView, ("ShintView", 0.2, 92, 0)),
        ];
        if (encoderProcessor > 0)
        {
            programs.Add(Program("handbrake", "HandBrake", ("HandBrake", encoderProcessor, 1320, 24)));
        }

        return [.. programs];
    }

    private static ProgramUsage Program(
        string id, string name, params (string Name, double Processor, double Memory, double Disk)[] processes) =>
        Program(id, name, ProgramLock.None, processes);

    private static ProgramUsage Program(
        string id,
        string name,
        ProgramLock programLock,
        params (string Name, double Processor, double Memory, double Disk)[] processes) => new(
        id,
        name,
        programLock,
        [
            .. processes.Select(process => new ProcessUsage(
                process.Name, process.Processor, (long)(process.Memory * Megabyte), process.Disk * Megabyte)),
        ]);
}
