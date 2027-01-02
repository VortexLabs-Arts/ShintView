using System.Globalization;
using ShintView.App.Theme;
using ShintView.Core.Hardware;
using ShintView.Core.Languages;

namespace ShintView.App.ViewModels;

public static class PartText
{
    private static Localizer Text => Texts.Current;

    public static void Describe(PartRow row)
    {
        row.Name = NameOf(row.Kind);
        row.Sentence = SentenceOf(row.Part);
        row.HasProblem = row.Part is DrivesPart failing && failing.Drives.Any(IsSick);
        row.Groups = row.Part is { } part and not BatteryPart { IsPresent: false } ? FactsOf(part) : [];
    }

    public static string NameOf(PartKind kind) => Text[kind switch
    {
        PartKind.Processor => "measure.processor.any",
        PartKind.Board => "part.board",
        PartKind.Memory => "measure.memory.any",
        PartKind.Graphics => "measure.graphics.any",
        PartKind.Drives => "part.drives",
        PartKind.Screens => "part.screens",
        PartKind.Battery => "part.battery",
        PartKind.Devices => "check.devices.name",
        PartKind.Cable => "check.cable.name",
        PartKind.Restart => "check.restart.name",
        PartKind.Update => "check.update.name",
        PartKind.Power => "check.power.name",
        PartKind.Protection => "part.protection",
        PartKind.InstalledUpdates => "part.updates.installed",
        PartKind.WaitingUpdates => "part.updates.waiting",
        PartKind.Security => "part.security",
        _ => "part.windows",
    }];

    public static string? Rate(double? hertz) => hertz is { } rate ? $"{rate.ToString("0.#", Culture)}\u00A0Hz" : null;

    public static string MemorySpeed(int speed) => $"{Number(speed)}\u00A0MT/s";

    public static string BiosOf(BoardPart? board) => board switch
    {
        { BiosVersion: { } version, BiosDate: { } date } => $"{version}, {date.ToString("d MMMM yyyy", Culture)}",
        { BiosVersion: { } version } => version,
        _ => Text["measure.unavailable"],
    };

    /// <summary>The brand and the model of a part, or nothing when it has none to give.</summary>
    public static string? IdentityOf(PcPart? part) => part switch
    {
        ProcessorPart processor => processor.Name,
        BoardPart { Model: { } model } board => Join(board.Maker, model),
        MemoryPart { Sticks: { Count: > 0 } sticks } => InOneSentence(sticks.Select(stick => stick.Maker ?? Text["part.maker.unknown"]).Distinct()),
        GraphicsPart { Cards.Count: > 0 } graphics => string.Join(", ", graphics.Cards.Select(card => card.Name ?? Text["part.unnamed"])),
        _ => null,
    };

    public static IReadOnlyList<PartFacts> DriversOf(GraphicsPart? graphics) =>
        Groups(graphics?.Cards ?? [], card => card.Name, card => [Fact("part.graphics.driver", card.DriverVersion)]);

    private static string SentenceOf(PcPart? part) => part switch
    {
        ProcessorPart { Name: { } name, Cores: { } cores } => Text.Format("part.processor.sentence", ("name", name), ("cores", Number(cores))),
        ProcessorPart { Name: { } name } => name,
        BoardPart { Model: { } model } board => Text.Format("part.board.sentence", ("name", Join(board.Maker, model))),
        MemoryPart { Total: { } total } memory => MemorySentence(memory, Texts.Format.Size(total)),
        GraphicsPart { Cards.Count: > 0 } graphics => GraphicsSentence(graphics.Cards),
        DrivesPart { Drives.Count: > 0 } drives => DrivesSentence(drives.Drives),
        ScreensPart { Screens.Count: > 0 } screens => ScreensSentence(screens.Screens),
        BatteryPart { IsPresent: false } => Text["part.battery.absent"],
        BatteryPart { KeptPercent: { } kept } => Text.Format("part.battery.sentence", ("percent", Texts.Format.Percent(kept))),
        BatteryPart => Text["part.battery.unknown"],
        WindowsPart { Edition: { } edition } windows => windows.Version is { } version
            ? Text.Format("part.windows.sentence", ("edition", edition), ("version", version))
            : edition,
        _ => Text["measure.unavailable"],
    };

    private static string MemorySentence(MemoryPart memory, string total)
    {
        var sentence = memory.Modules switch
        {
            1 => Text.Format("part.memory.one", ("total", total)),
            > 1 and { } modules => Text.Format("part.memory.many", ("total", total), ("modules", Number(modules))),
            _ => Text.Format("part.memory.total", ("total", total)),
        };
        return (memory.Slots - memory.Modules) switch
        {
            0 => $"{sentence} {Text["part.memory.free.none"]}",
            1 => $"{sentence} {Text["part.memory.free.one"]}",
            > 1 and { } free => $"{sentence} {Text.Format("part.memory.free.many", ("free", Number(free)))}",
            _ => sentence,
        };
    }

    private static string GraphicsSentence(IReadOnlyList<GraphicsCard> cards)
    {
        var main = cards.FirstOrDefault(card => card.IsDedicated == true) ?? cards[0];
        var name = main.Name ?? Text["measure.unavailable"];
        return main switch
        {
            { IsDedicated: true, Memory: { } memory } =>
                Text.Format("part.graphics.dedicated.memory", ("name", name), ("memory", Texts.Format.Size(memory))),
            { IsDedicated: true } => Text.Format("part.graphics.dedicated", ("name", name)),
            { IsDedicated: false } => Text.Format("part.graphics.integrated", ("name", name)),
            _ => name,
        };
    }

    private static string DrivesSentence(IReadOnlyList<PhysicalDrive> drives)
    {
        var list = InOneSentence(drives.Select(drive => drive.Size is { } size
            ? Text.Format("part.drives.item", ("kind", Text[DriveKey(drive.Kind)]), ("size", DriveSize(size)))
            : Text[DriveKey(drive.Kind)]));
        return drives.Any(drive => drive.Health == DriveHealth.FailurePredicted) ? $"{list}. {Text["part.drives.failing"]}"
            : drives is [{ Health: DriveHealth.Errors }] ? $"{list}. {Text["part.drives.health.errors"]}."
            : drives.Any(drive => drive.Health == DriveHealth.Errors) ? $"{list}. {Text["part.drives.errors"]}"
            : drives.All(drive => drive.Health == DriveHealth.Good) ? $"{list}. {Text["part.drives.healthy"]}"
            : $"{list}.";
    }

    private static bool IsSick(PhysicalDrive drive) => drive.Health is DriveHealth.Errors or DriveHealth.FailurePredicted;

    private static string InOneSentence(IEnumerable<string> items) => string.Join(", ", items.Select((item, index) =>
        index > 0 && char.IsLower(item[1]) ? $"{char.ToLower(item[0], Culture)}{item[1..]}" : item));

    private static string ScreensSentence(IReadOnlyList<PcScreen> screens)
    {
        var list = string.Join(", ", screens.Select(screen => Definition(screen) is { } definition
            ? Rate(screen.Hertz) is { } rate ? Text.Format("part.screens.item", ("definition", definition), ("rate", rate)) : definition
            : Text["measure.unavailable"]));
        return screens.Count == 1 ? $"{list}." : Text.Format("part.screens.many", ("count", Number(screens.Count)), ("list", list));
    }

    private static IReadOnlyList<PartFacts> FactsOf(PcPart part) => part switch
    {
        ProcessorPart processor =>
        [
            new(null,
            [
                Fact("part.maker", processor.Maker),
                Fact("part.model", processor.Model),
                Fact("part.processor.cores", Number(processor.Cores)),
                Fact("part.processor.threads", Number(processor.Threads)),
                Fact("part.processor.speed", processor.Gigahertz is { } speed ? $"{speed.ToString("0.0", Culture)}\u00A0GHz" : null),
            ]),
        ],
        BoardPart board =>
        [
            new(null,
            [
                Fact("part.maker", board.Maker),
                Fact("part.model", board.Model),
                Fact("part.board.bios", board.BiosVersion),
                Fact("part.board.date", board.BiosDate?.ToString("d MMMM yyyy", Culture)),
            ]),
        ],
        MemoryPart memory =>
        [
            new(null,
            [
                Fact("part.memory.amount", memory.Total is { } total ? Texts.Format.Size(total) : null),
                Fact("part.memory.kind", memory.Kind),
                Fact("part.memory.speed", memory.Speed is { } speed ? MemorySpeed(speed) : null),
                Fact("part.memory.modules", Number(memory.Modules)),
                Fact("part.memory.free", Number(memory.Slots - memory.Modules)),
            ]),
            .. (memory.Sticks ?? []).Select((stick, index) => new PartFacts(
                stick.IsSoldered ? Text["part.memory.soldered"] : Text.Format("part.memory.stick", ("number", Number(index + 1))),
                [
                    new(Text["part.maker"], stick.Maker ?? Text["part.maker.unknown"]),
                    Fact("part.memory.reference", stick.Reference),
                    Fact("part.drives.size", stick.Size is { } size ? Texts.Format.Size(size) : null),
                    Fact("part.memory.speed", stick.Speed is { } speed ? MemorySpeed(speed) : null),
                    .. stick.Place is { } place ? (DialogFact[])[Fact("part.memory.place", place)] : [],
                ])),
        ],
        GraphicsPart graphics => Groups(graphics.Cards, card => card.Name, card =>
        [
            Fact("part.graphics.kind", card.IsDedicated is { } isDedicated
                ? Text[isDedicated ? "part.graphics.kind.dedicated" : "part.graphics.kind.integrated"]
                : null),
            Fact("part.graphics.memory", card.IsDedicated == false
                ? Text["part.graphics.shared"]
                : card.Memory is { } memory ? Texts.Format.Size(memory) : null),
            new(Text["part.graphics.chip"], card.ChipMaker ?? Text["part.maker.unknown"]),
            .. card.IsDedicated == true ? (DialogFact[])[new(Text["part.graphics.card"], card.CardMaker ?? Text["part.maker.unknown"])] : [],
            Fact("part.graphics.driver", card.DriverVersion),
        ]),
        DrivesPart drives => Groups(drives.Drives, drive => drive.Name, drive =>
        [
            Fact("part.drives.kind", drive.Kind == DriveKind.Unknown ? null : Text[DriveKey(drive.Kind)]),
            Fact("part.drives.size", drive.Size is { } size ? DriveSize(size) : null),
            Fact("part.drives.health", drive.Health switch
            {
                DriveHealth.Good => Text["part.drives.health.good"],
                DriveHealth.Errors => Text["part.drives.health.errors"],
                DriveHealth.FailurePredicted => Text["part.drives.health.failing"],
                _ => null,
            }),
        ]),
        ScreensPart screens => Groups(screens.Screens, screen => screen.Name, screen =>
        [
            Fact("part.screens.definition", Definition(screen)),
            Fact("part.screens.rate", Rate(screen.Hertz)),
        ]),
        BatteryPart battery =>
        [
            new(null,
            [
                Fact("part.battery.designed", Energy(battery.DesignedCapacity)),
                Fact("part.battery.full", Energy(battery.FullCapacity)),
                Fact("part.battery.wear", battery.KeptPercent is { } kept ? Texts.Format.Percent(100 - kept) : null),
            ]),
        ],
        WindowsPart windows =>
        [
            new(null,
            [
                Fact("part.windows.edition", windows.Edition),
                Fact("part.windows.version", windows.Version),
                Fact("part.windows.build", windows.Build),
            ]),
        ],
        _ => [],
    };

    private static IReadOnlyList<PartFacts> Groups<T>(
        IReadOnlyList<T> items, Func<T, string?> nameOf, Func<T, IReadOnlyList<DialogFact>> factsOf) =>
        [.. items.Select(item => new PartFacts(nameOf(item) ?? Text["part.unnamed"], factsOf(item)))];

    private static CultureInfo Culture => Texts.Current.Culture;

    private static DialogFact Fact(string key, string? value) => new(Text[key], value ?? Text["measure.unavailable"]);

    private static string? Number(int? value) => value?.ToString("N0", Culture).Replace('\u202F', '\u00A0');

    private static string Number(int value) => Number((int?)value)!;

    private static string Join(string? maker, string model) =>
        maker is null || model.StartsWith(maker, StringComparison.OrdinalIgnoreCase) ? model : $"{maker} {model}";

    private static string? Definition(PcScreen screen) =>
        screen is { Width: { } width, Height: { } height } ? $"{width}\u00A0×\u00A0{height}" : null;

    private static string? Energy(long? milliwattHours) =>
        milliwattHours is { } energy ? $"{(energy / 1000.0).ToString("0.0", Culture)}\u00A0Wh" : null;

    private static string DriveSize(long bytes)
    {
        const double gigabyte = 1e9;
        var gigabytes = bytes / gigabyte;
        var (value, unit) = gigabytes >= 995 ? (gigabytes / 1000, "unit.tera") : (gigabytes, "unit.giga");
        return $"{value.ToString(unit == "unit.tera" ? "0.#" : "0", Culture)}\u00A0{Text[unit]}";
    }

    private static string DriveKey(DriveKind kind) => kind switch
    {
        DriveKind.HardDisk => "part.drives.hdd",
        DriveKind.Ssd => "part.drives.ssd",
        DriveKind.NvmeSsd => "part.drives.nvme",
        DriveKind.Usb => "part.drives.usb",
        _ => "part.drives.unknown",
    };
}
