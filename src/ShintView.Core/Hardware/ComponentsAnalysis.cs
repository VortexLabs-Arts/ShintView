using System.Text.Json.Serialization;

namespace ShintView.Core.Hardware;

public sealed record ComponentsAnalysis(DateTimeOffset Time, IReadOnlyList<PcPart> Parts)
{
    [JsonIgnore]
    public DateOnly Day => DateOnly.FromDateTime(Time.DateTime);

    public T? Find<T>()
        where T : PcPart => Parts.OfType<T>().FirstOrDefault();

    public PcPart? Find(PartKind kind) => kind switch
    {
        PartKind.Processor => Find<ProcessorPart>(),
        PartKind.Board => Find<BoardPart>(),
        PartKind.Memory => Find<MemoryPart>(),
        PartKind.Graphics => Find<GraphicsPart>(),
        PartKind.Drives => Find<DrivesPart>(),
        PartKind.Screens => Find<ScreensPart>(),
        PartKind.Battery => Find<BatteryPart>(),
        _ => Find<WindowsPart>(),
    };
}
