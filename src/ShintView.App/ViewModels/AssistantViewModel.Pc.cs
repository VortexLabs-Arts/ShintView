using CommunityToolkit.Mvvm.Input;
using ShintView.Core.Hardware;
using ShintView.Core.Services;

namespace ShintView.App.ViewModels;

public sealed partial class AssistantViewModel
{
    private const int ShownChanges = 8;
    private static readonly TimeSpan OldestSecurityCheck = TimeSpan.FromMinutes(10);

    private async Task<ComponentsAnalysis?> FindComponentsAsync(AnswerViewModel answer, TimeSpan? oldest = null)
    {
        answer.Searching = Text["components.running"];
        answer.State = AnswerState.Searching;
        var analysis = await _doors.Components.FindAsync(oldest);
        answer.Action = new AnswerAction(Text["answer.components.action"], new RelayCommand(_doors.OpenComponents));
        answer.Headline = analysis is null ? Text["components.failed"] : answer.Headline;
        return analysis;
    }

    private async Task FillComponentsAsync(AnswerViewModel answer)
    {
        if (await FindComponentsAsync(answer) is null)
        {
            return;
        }

        var components = _doors.Components;
        answer.Headline = Text["answer.components"];
        answer.Detail = components.Date;
        answer.Rows = [.. components.Rows.Select(row => new AnswerRow(row.Name, null, "") { Icon = row.Icon, Text = row.Sentence })];
        answer.Parts = components;
    }

    private async Task FillSecurityCheckAsync(AnswerViewModel answer)
    {
        if (await FindComponentsAsync(answer, OldestSecurityCheck) is not { } analysis)
        {
            return;
        }

        var checks = PcChecks.Of(analysis).Where(check => PcChecks.IsAboutSecurity(check.Kind)).OrderByDescending(check => check.Result == CheckResult.Watch).ToArray();
        answer.Headline = checks.Any(check => check.Result == CheckResult.Watch) ? CheckText.Headline(checks) : Text["check.headline.partial"];
        answer.Detail = CheckText.Date(analysis);
        answer.Note = Text["components.security.note"];
        answer.Rows =
        [
            .. checks.Select(check => new AnswerRow(CheckText.NameOf(check, analysis), null, "")
            {
                Icon = check.Result switch
                {
                    CheckResult.Good => "Icon.Check",
                    CheckResult.Watch => "Icon.Watch",
                    _ => "Icon.Info",
                },
                Text = CheckText.FindingOf(check, analysis),
            }),
        ];
    }

    private async Task FillFreeSpaceAsync(AnswerViewModel answer)
    {
        await _disk.RefreshDrivesAsync();
        var drives = _disk.Drives;
        var named = drives.FirstOrDefault(choice => answer.Typed?.Contains(choice.Drive.Root[..2], StringComparison.OrdinalIgnoreCase) == true);
        if ((named ?? (drives.Count > 0 ? drives[0] : null)) is not { } first)
        {
            answer.Headline = Text["answer.free.none"];
            return;
        }

        answer.Headline = Text.Format("answer.free", ("size", FreeOn(first.Drive)), ("disk", first.Name));
        answer.Rows = [.. drives.Select(choice => new AnswerRow(choice.Name, choice.Usage, FreeOn(choice.Drive)) { Icon = "Icon.Disk", Percent = choice.Percent })];
        answer.Action = new AnswerAction(Text["home.action.disk"], new RelayCommand(() => _doors.Disk(DiskFilter.Everything)));
    }

    private static string FreeOn(DiskDrive drive) => Format.Size(drive.Total - drive.Used);

    private async Task FillChangesAsync(AnswerViewModel answer, PastViewModel past)
    {
        answer.Searching = Text["past.loading.title"];
        answer.State = AnswerState.Searching;
        await past.LookAsync();
        var rows = new List<AnswerRow>();
        var day = "";
        foreach (var change in past.Changes)
        {
            day = change.Day ?? day;
            rows.Add(new AnswerRow(change.Name, change.When.Length > 0 ? Line(change.What, change.When) : change.What, day) { Icon = change.Icon });
        }

        answer.Rows = [.. rows.Take(ShownFor(answer, ShownChanges))];
        answer.Headline = rows.Count switch
        {
            0 => Text["past.empty.title"],
            1 => Text["answer.changes.one"],
            _ => Text.Format("answer.changes", ("count", Format.Count(rows.Count))),
        };
        answer.Detail = rows.Count == 0 ? Text["past.empty.text"] : CountNoteOf(answer, rows.Count);
        answer.Action = new AnswerAction(Text["past.open"], new RelayCommand(_doors.OpenChanges));
    }

    // The search uses the internet: it only starts on its own page, with its own button.
    private void FillUpdates(AnswerViewModel answer, SoftwareUpdatesViewModel software)
    {
        var waiting = software.Rows.Where(row => !row.IsUpdated).ToArray();
        answer.Headline = waiting.Length switch
        {
            0 => software.Title,
            1 => Text["answer.updates.one"],
            _ => Text.Format("answer.updates", ("count", Format.Count(waiting.Length))),
        };
        answer.Rows = [.. waiting.Take(ShownFor(answer, ShownItems)).Select(row => new AnswerRow(row.Name, row.Versions, "") { Initial = row.Initial })];
        answer.Detail = waiting.Length == 0 ? software.Message : CountNoteOf(answer, waiting.Length);
        answer.Action = new AnswerAction(Text["answer.updates.action"], new RelayCommand(_doors.Updates));
    }
}
