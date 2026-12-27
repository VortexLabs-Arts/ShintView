using ShintView.App.Theme;
using ShintView.Core.Alerts;
using ShintView.Core.Hardware;
using ShintView.Core.Services;

namespace ShintView.App.ViewModels;

public static class DiagnosisReport
{
    private static readonly PartKind[] UsefulParts = [PartKind.Processor, PartKind.Memory, PartKind.Graphics, PartKind.Drives, PartKind.Windows];

    public static async Task<string> WriteAsync(PcReading reading, IHardware hardware, ComponentsAnalysis? analysis)
    {
        var text = Texts.Current;
        var format = Texts.Format;
        var colon = text["components.colon"];
        var snapshot = reading.Snapshot;
        var diagnosis = DiagnosisText.From(WithoutPrivateName(reading.Verdict.Main), snapshot);
        var parts = await Task.WhenAll(UsefulParts.Select(async kind => new PartRow(kind) { Part = await ReadAsync(hardware, kind) }));
        foreach (var part in parts)
        {
            PartText.Describe(part);
        }

        return string.Join(Environment.NewLine,
        [
            text.Format("report.header", ("date", format.Moment(snapshot.Time))),
            "",
            diagnosis.Title,
            diagnosis.Cause,
            diagnosis.Advice,
            "",
            Line("measure.processor.any", format.Percent(snapshot.ProcessorPercent)),
            Line("measure.memory.any", Used(snapshot.MemoryUsed, snapshot.MemoryTotal)),
            Line("measure.graphics.any", snapshot.GraphicsPercent is { } graphics ? format.Percent(graphics) : text["measure.unavailable"]),
            Line("measure.disk.any", Used(snapshot.DiskUsed, snapshot.DiskTotal)),
            "",
            .. parts.Where(part => part.Part is not null).Select(part => $"{part.Name}{colon} {part.Sentence}"),
            .. analysis is null ? (string[])[] : ["", .. ChecksOf(analysis)],
        ]);

        IEnumerable<string> ChecksOf(ComponentsAnalysis known)
        {
            var checks = PcChecks.Of(known).Where(check => check.Result == CheckResult.Watch).ToArray();
            return
            [
                $"{CheckText.Date(known)}{colon} {CheckText.Headline(checks.Length)}",
                .. checks.Select(check => $"- {CheckText.NameOf(check, known)}{colon} {CheckText.FindingOf(check, known)}"),
            ];
        }

        string Line(string key, string value) => $"{text[key]}{colon} {value}";

        string Used(long used, long total) => text.Format("measure.used", ("used", format.Size(used)), ("total", format.Size(total)));
    }

    private static Diagnosis WithoutPrivateName(Diagnosis diagnosis) =>
        diagnosis.Program is { } program && (program.IsNamedAfterItsFile || PrivateName.IsIn(program.Name))
            ? diagnosis with { Program = program with { Name = Texts.Current["report.program"] } }
            : diagnosis;

    private static async Task<PcPart?> ReadAsync(IHardware hardware, PartKind kind)
    {
        try
        {
            return await hardware.ReadAsync(kind).WaitAsync(TimeSpan.FromSeconds(5));
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            System.Diagnostics.Trace.TraceError("{0} cannot be read for the diagnosis: {1}", kind, error);
            return null;
        }
    }
}
