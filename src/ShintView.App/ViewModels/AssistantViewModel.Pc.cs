using CommunityToolkit.Mvvm.Input;
using ShintView.Core.Assistant;
using ShintView.Core.Hardware;
using ShintView.Core.Programs;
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

    private async Task FillApplicationsAsync(AnswerViewModel answer)
    {
        answer.Searching = Text["installed.loading.title"];
        answer.State = AnswerState.Searching;
        var applications = await _programs.Installed.FindAsync();
        answer.Action = new AnswerAction(Text["answer.applications.action"], new RelayCommand(_doors.Installed));
        answer.Detail = Text["installed.store"];
        if (applications.Count == 0)
        {
            answer.Headline = Text["installed.failed.title"];
            return;
        }

        AiSubject[] subjects = [.. applications.Select(application => new AiSubject(application.Name) { ApplicationId = application.ApplicationId })];
        var named = answer.Typed is { } question ? ProgramNames.NamedIn(question, subjects) : [];
        var unknown = named.Count == 0 && answer.Typed is { } typed ? ProgramNames.KnownIn(typed)?.Name : null;
        if (unknown is not null)
        {
            answer.Headline = Text.Format("answer.applications.missing", ("name", unknown));
            return;
        }

        var found = named.Count > 0
            ? [.. applications.Where(application => named.Any(subject => subject.ApplicationId == application.ApplicationId))]
            : applications.OrderByDescending(application => application.Size).ToArray();
        answer.Headline = found switch
        {
            _ when named.Count == 0 => Text.Format("answer.applications", ("count", Format.Count(found.Length))),
            [var only] => Text.Format("answer.applications.one", ("name", only.Name)),
            _ => Text.Format("answer.applications.several", ("names", string.Join(", ", found.Select(application => application.Name)))),
        };
        answer.Rows = [.. found.Take(ShownFor(answer, ShownStartup)).Select(DescribeApplication)];
        answer.Detail = named.Count > 0 ? null : Together(Text["answer.applications.detail"], CountNoteOf(answer, found.Length), answer.Detail);
    }

    private AnswerRow DescribeApplication(FoundItem application) => new(
        application.Name,
        string.Join(", ", new[]
        {
            application.Publisher ?? Text["sheet.publisher.unknown"],
            application.Version is { } version ? Text.Format("answer.applications.version", ("version", version)) : null,
            application.Modified is { } date ? Text.Format("answer.applications.date", ("date", Format.Date(date))) : null,
        }.OfType<string>()),
        application.Size > 0 ? Format.Size(application.Size) : Text["disk.size.unknown"])
    {
        Initial = application.Name[..1],
        Picture = application.Icon is { } icon ? _pictures[icon] : null,
    };

    private void FillAiInUse(AnswerViewModel answer, LocalModel model)
    {
        answer.Headline = Text.Format("answer.ai", ("name", model.Name));
        answer.Detail = Text["answer.ai.detail"];
        answer.Rows =
        [
            new(Text["answer.ai.software"], null, AiChoiceViewModel.NameOf(model.Software)),
            .. model.MemoryNeeded > 0 ? (AnswerRow[])[new(Text["ai.memory.needed"], null, Format.Size(model.MemoryNeeded))] : [],
            .. model.Size > 0 ? (AnswerRow[])[new(Text["part.drives.size"], null, Format.Size(model.Size))] : [],
        ];
        answer.Action = new AnswerAction(Text["assistant.change"], ChooseAiCommand);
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
