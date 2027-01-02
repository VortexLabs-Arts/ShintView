using ShintView.Core.Assistant;
using ShintView.Core.Hardware;

namespace ShintView.App.ViewModels;

public sealed partial class AssistantViewModel
{
    private sealed record PartAnswer(string Name, string Icon, string Sentence)
    {
        /// <summary>The brand and the model alone, when there are some.</summary>
        public string? Identity { get; init; }

        public IReadOnlyList<PartFacts> Groups { get; init; } = [];
    }

    private async Task FillComponentsAsync(AnswerViewModel answer)
    {
        var asked = answer.Typed is { } question ? AskedParts.In(question) : [];
        var oldest = asked.Any(IsOfTheMoment) ? OldestSecurityCheck : (TimeSpan?)null;

        // An analysis kept by an older version does not know the memory modules.
        if (_doors.Components.Analysis?.Find(PartKind.Memory) is MemoryPart { Sticks: null } && (asked.Count == 0 || asked.Contains(AskedPart.Memory)))
        {
            oldest = TimeSpan.Zero;
        }

        if (await FindComponentsAsync(answer, oldest) is not { } analysis)
        {
            return;
        }

        answer.Detail = _doors.Components.Date;
        if (asked.Count == 0)
        {
            FillEveryPart(answer);
            return;
        }

        PartAnswer[] parts = [.. asked.Select(part => Describe(part, analysis))];
        answer.Headline = parts is [var only] ? $"{only.Name}{Text["components.colon"]} {only.Identity ?? only.Sentence}" : Text["answer.components.asked"];
        answer.Detail = parts is [{ Identity: not null } known] ? $"{known.Sentence} {answer.Detail}" : answer.Detail;
        answer.Note = WatchedIn(asked, analysis);
        answer.Rows = [.. parts.SelectMany(part => RowsOf(part, isAlone: parts.Length == 1))];
    }

    private static string? WatchedIn(IReadOnlyList<AskedPart> asked, ComponentsAnalysis analysis)
    {
        var kinds = asked.SelectMany(part => (CheckKind[])(part switch
        {
            AskedPart.Memory => [CheckKind.MemoryModules, CheckKind.MemorySpeed],
            AskedPart.Drives => [CheckKind.DriveHealth, CheckKind.WindowsDrive],
            AskedPart.Screens => [CheckKind.Screen],
            AskedPart.Battery => [CheckKind.Battery],
            _ => [],
        })).ToHashSet();
        var watched = PcChecks.Of(analysis).Where(check => check.Result == CheckResult.Watch && kinds.Contains(check.Kind)).ToArray();
        return watched.Length == 0 ? null : string.Join(
            '\n', watched.Select(check => $"{CheckText.NameOf(check, analysis)}{Text["components.colon"]} {CheckText.FindingOf(check, analysis)}"));
    }

    private void FillEveryPart(AnswerViewModel answer)
    {
        var components = _doors.Components;
        answer.Headline = Text["answer.components"];
        answer.Rows =
        [
            .. components.Rows.Select(row => new AnswerRow(row.Name, null, "") { Icon = row.Icon, Text = row.Sentence }),
            .. components.PowerSupply.Note is { } note ? (AnswerRow[])[new(PowerSupplyViewModel.Name, null, "") { Icon = "Icon.Bolt", Text = note }] : [],
        ];
        answer.Sheet = components;
    }

    private static bool IsOfTheMoment(AskedPart part) =>
        part is AskedPart.Battery or AskedPart.Drivers or AskedPart.Cable or AskedPart.Restart or AskedPart.Power or AskedPart.Drives;

    private static IEnumerable<AnswerRow> RowsOf(PartAnswer part, bool isAlone)
    {
        if (!isAlone)
        {
            yield return new AnswerRow(part.Name, null, "") { Icon = part.Icon, Text = part.Sentence };
        }

        foreach (var group in part.Groups)
        {
            if (group.Title is { } title)
            {
                yield return new AnswerRow(title, null, "")
                {
                    Icon = part.Icon,
                    Text = string.Join(", ", group.Facts.Select(fact => $"{fact.Label}{Text["components.colon"]} {fact.Value}")),
                };
                continue;
            }

            foreach (var fact in group.Facts)
            {
                yield return new AnswerRow(fact.Label, null, fact.Value);
            }
        }
    }

    private PartAnswer Describe(AskedPart part, ComponentsAnalysis analysis) => part switch
    {
        AskedPart.Processor => OfRow(PartKind.Processor),
        AskedPart.Board => OfRow(PartKind.Board),
        AskedPart.Bios => OfRow(PartKind.Board) with { Name = "BIOS", Identity = null, Sentence = PartText.BiosOf(analysis.Find(PartKind.Board) as BoardPart) },
        AskedPart.Memory => OfRow(PartKind.Memory),
        AskedPart.Graphics => OfRow(PartKind.Graphics) is var graphics && _doors.Pc()?.Snapshot.GraphicsPercent is { } use
            ? graphics with { Groups = [.. graphics.Groups, new PartFacts(null, [new(Text["sheet.use"], Format.Percent(use))])] }
            : graphics,
        AskedPart.Drives => OfRow(PartKind.Drives),
        AskedPart.Screens => OfRow(PartKind.Screens),
        AskedPart.Battery => OfRow(PartKind.Battery),
        AskedPart.Windows => OfRow(PartKind.Windows),
        AskedPart.Drivers => OfCheck(CheckKind.Devices, PartKind.Devices, "Icon.Board", analysis) with
        {
            Groups = PartText.DriversOf(analysis.Find(PartKind.Graphics) as GraphicsPart),
        },
        AskedPart.Cable => OfCheck(CheckKind.Cable, PartKind.Cable, "Icon.Network", analysis),
        AskedPart.Restart => OfCheck(CheckKind.Restart, PartKind.Restart, "Icon.Clock", analysis),
        AskedPart.Power => OfCheck(CheckKind.Power, PartKind.Power, "Icon.Speed", analysis),
        _ => new PartAnswer(PowerSupplyViewModel.Name, "Icon.Bolt", _doors.Components.PowerSupply.Sentence),
    };

    private PartAnswer OfRow(PartKind kind)
    {
        var row = _doors.Components.Rows.First(row => row.Kind == kind);
        return new PartAnswer(row.Name, row.Icon, row.Sentence) { Identity = PartText.IdentityOf(row.Part), Groups = row.Groups };
    }

    private static PartAnswer OfCheck(CheckKind kind, PartKind part, string icon, ComponentsAnalysis analysis) =>
        PcChecks.Of(analysis).FirstOrDefault(check => check.Kind == kind) is { } check
            ? new PartAnswer(CheckText.NameOf(check, analysis), icon, CheckText.FindingOf(check, analysis))
            : new PartAnswer(PartText.NameOf(part), icon, Text["measure.unavailable"]);
}
