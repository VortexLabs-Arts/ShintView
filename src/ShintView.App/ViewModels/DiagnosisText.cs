using ShintView.App.Theme;
using ShintView.Core.Alerts;
using ShintView.Core.Measures;

namespace ShintView.App.ViewModels;

public sealed record DiagnosisText(string Title, string Cause, string Advice)
{
    public static DiagnosisText From(Diagnosis diagnosis, SystemSnapshot snapshot)
    {
        var format = Texts.Format;
        (string, string)[] values =
        [
            ("program", diagnosis.Program?.Name ?? "Windows"),
            ("used", format.Size(diagnosis.Program?.MemoryBytes ?? snapshot.MemoryUsed)),
            ("total", format.Size(snapshot.MemoryTotal)),
            ("disk", snapshot.DiskName),
            ("percent", format.Percent(diagnosis.Cause is { } cause ? snapshot.PercentOf(cause) ?? 0 : 0)),
            ("free", format.Size(snapshot.DiskTotal - snapshot.DiskUsed)),
            ("duration", format.Minutes(Math.Max(1, (int)diagnosis.Duration.TotalMinutes))),
        ];
        var key = $"diagnosis.{diagnosis.Message}";
        return new DiagnosisText(
            Texts.Current.Format($"{key}.title", values),
            Texts.Current.Format($"{key}.cause", values),
            Texts.Current.Format($"{key}.advice", values));
    }
}
