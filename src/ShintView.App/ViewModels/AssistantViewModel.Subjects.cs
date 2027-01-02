using CommunityToolkit.Mvvm.Input;
using ShintView.App.Theme;
using ShintView.Core.Assistant;
using ShintView.Core.Disk;
using ShintView.Core.Measures;
using ShintView.Core.Programs;
using ShintView.Core.Services;

namespace ShintView.App.ViewModels;

public sealed partial class AssistantViewModel
{
    private const int ShortestInstallFolder = 3;
    private const int ShownChoices = 8;

    private async Task<IReadOnlyList<AiSubject>> FindSubjectsAsync()
    {
        var applications = (await _disk.LookAsync(DiskFilter.Applications)).Items;
        List<AiSubject> subjects =
        [
            .. (_doors.Pc()?.Programs ?? []).Select(program => new AiSubject(program.Name)
            {
                ProgramId = program.Id, Folder = FolderOf(program.Id), Memory = program.MemoryBytes, ApplicationId = ApplicationOf(program.Id, applications),
            }),
        ];
        foreach (var entry in _programs.Startup is { } startup ? await startup.LoadAsync() : [])
        {
            var started = new AiSubject(entry.Name)
            {
                ProgramId = entry.ProgramId,
                Startup = entry,
                Folder = FolderOf(entry.ProgramId),
                ApplicationId = ApplicationOf(entry.ProgramId, applications),
            };
            Join(subjects, started, subject => subject.Startup is null && (entry.ProgramId is null
                ? ProgramNames.IsSameName(subject, started)
                : string.Equals(subject.ProgramId, entry.ProgramId, StringComparison.OrdinalIgnoreCase)));
        }

        foreach (var application in applications)
        {
            var installed = new AiSubject(application.Name)
            {
                ApplicationId = application.ApplicationId,
                Publisher = application.Publisher,
                Folder = application.InstallFolder,
            };
            Join(subjects, installed, subject => ProgramNames.IsSameName(subject, installed)
                && (subject.ApplicationId == installed.ApplicationId || (subject.ApplicationId is null && (subject.Folder is null || installed.Folder is null))));
        }

        return subjects;
    }

    private static void Join(List<AiSubject> subjects, AiSubject found, Predicate<AiSubject> isSame)
    {
        if (subjects.FindAll(isSame) is not [var only])
        {
            subjects.Add(found);
            return;
        }

        subjects[subjects.IndexOf(only)] = only with
        {
            Startup = only.Startup ?? found.Startup,
            ApplicationId = only.ApplicationId ?? found.ApplicationId,
            Publisher = only.Publisher ?? found.Publisher,
            Folder = only.Folder ?? found.Folder,
        };
    }

    private static string? FolderOf(string? program) => program?.LastIndexOf('\\') is { } end and > 0 ? program[..end] : null;

    private static string? ApplicationOf(string? program, IReadOnlyList<FoundItem> applications) => program is null ? null : applications
        .Where(application => application.Location.Split('\\', StringSplitOptions.RemoveEmptyEntries).Length >= ShortestInstallFolder
            && FolderPath.IsSameOrInside(program, application.Location))
        .MaxBy(application => application.Location.Length)?.ApplicationId;

    private bool CanBe(AiSubject subject, AssistantTopic topic) => topic switch
    {
        AssistantTopic.CloseProgram or AssistantTopic.Memory or AssistantTopic.Processor => Running(subject.ProgramId) is not null,
        AssistantTopic.StartupOn or AssistantTopic.StartupOff => subject.Startup is not null,
        AssistantTopic.Uninstall or AssistantTopic.Space => subject.ApplicationId is not null,
        _ => true,
    };

    // Two entries can lead to the same program: only one is offered.
    private static string? ThingOf(AiSubject subject, AssistantTopic topic) => topic switch
    {
        AssistantTopic.CloseProgram or AssistantTopic.Memory or AssistantTopic.Processor => subject.ProgramId,
        AssistantTopic.StartupOn or AssistantTopic.StartupOff => subject.Startup?.Id,
        AssistantTopic.Uninstall or AssistantTopic.Space => subject.ApplicationId,
        _ => subject.ApplicationId ?? subject.ProgramId ?? subject.Startup?.Id,
    };

    private AiSubject[] Suitable(IEnumerable<AiSubject> subjects, AssistantTopic topic) =>
        [.. subjects.Where(subject => CanBe(subject, topic)).DistinctBy(subject => ThingOf(subject, topic))];

    // When the AI chooses another program than the one written, the user decides.
    private AiSubject[] CandidatesFor(AnswerViewModel answer, AssistantReply reply)
    {
        if (answer.IsChosen || answer.Typed is not { } question || reply is not { NeedsSubject: true, Subject: { } subject })
        {
            return [];
        }

        var named = Suitable(ProgramNames.NamedIn(question, answer.Subjects), reply.Topic);
        var chosen = Suitable(answer.Subjects.Where(other => ProgramNames.IsSameName(other, subject)), reply.Topic);
        return named.Any(other => ProgramNames.IsSameName(other, subject)) ? named
            : named is [var only] ? [only, .. chosen]
            : chosen;
    }

    // The AI chose before the installed programs were known: the words of the question say more than its number.
    private async Task FindAgainAsync(AnswerViewModel answer)
    {
        if (answer is not { Typed: { } question, Reply: { Topic: AssistantTopic.Uninstall or AssistantTopic.Explain } reply })
        {
            return;
        }

        answer.Subjects = await FindSubjectsAsync();
        answer.Reply = reply with
        {
            Subject = Suitable(ProgramNames.NamedIn(question, answer.Subjects), reply.Topic).FirstOrDefault() ?? reply.Subject,
        };
    }

    private async Task FillChoicesAsync(AnswerViewModel answer, AiSubject[] candidates)
    {
        var rows = new List<AnswerRow>();
        foreach (var candidate in candidates.Take(ShownChoices))
        {
            var publisher = candidate.Publisher is null && candidate.ProgramId is not null
                ? ProgramSheetViewModel.PublisherOf(await ReadCardAsync(candidate))
                : ProgramSheetViewModel.PublisherOf(new ProgramCard(candidate.Publisher, null));
            rows.Add(new AnswerRow(candidate.Name, Line(publisher, candidate.Folder), candidate.Memory > 0 ? Format.Size(candidate.Memory) : "")
            {
                Initial = candidate.Name[..1],
                Picture = candidate.ProgramId is { } id ? _pictures[id] : null,
                Open = ChooseSubjectCommand,
                Target = candidate,
            });
        }

        answer.AsksToChoose = true;
        answer.Headline = Text["answer.several"];
        answer.Detail = candidates.Length > ShownChoices
            ? Text.Format("answer.several.cut", ("shown", Format.Count(ShownChoices)), ("count", Format.Count(candidates.Length)))
            : Text["answer.several.detail"];
        answer.Rows = rows;
    }

    [RelayCommand]
    private async Task ChooseSubjectAsync(AiSubject subject)
    {
        if (Answer?.Parts.FirstOrDefault(part => part.AsksToChoose && part.Rows.Any(row => ReferenceEquals(row.Target, subject))) is not { Reply: { } reply } answer)
        {
            return;
        }

        answer.AsksToChoose = false;
        answer.IsChosen = true;
        answer.Reply = reply with { Subject = subject };
        await FillAsync(answer);
        await FinishAsync(answer);
    }

    private async Task<ProgramCard> ReadCardAsync(AiSubject subject) => subject switch
    {
        { ProgramId: { } id } => await _services.Cards.ReadAsync(id),
        { ApplicationId: not null } => await _services.Cards.FindAsync(subject.Folder, subject.Publisher),
        _ => new ProgramCard(subject.Publisher, null),
    };

    // A small program can live in the folder of an antivirus, and lead to its removal.
    private async Task<bool> IsSecurityAsync(AiSubject subject)
    {
        if (SecuritySoftware.Includes(subject, await ReadCardAsync(subject)))
        {
            return true;
        }

        var applications = subject.ApplicationId is null ? [] : (await _disk.LookAsync(DiskFilter.Applications)).Items;
        return applications.FirstOrDefault(other => other.ApplicationId == subject.ApplicationId) is { } application
            && SecuritySoftware.Includes(
                new AiSubject(application.Name) { Publisher = application.Publisher },
                await _services.Cards.FindAsync(application.Location, application.Publisher));
    }

    private static string? WarningOf(AiSubject subject, ProgramCard card) =>
        SecuritySoftware.IsVpn(subject, card) ? Text["startup.caution.vpn"] : null;

    private async Task FillCardAsync(AnswerViewModel answer, AiSubject subject)
    {
        var card = await ReadCardAsync(subject);
        var publisher = ProgramSheetViewModel.PublisherOf(card);
        answer.Headline = card.About?.In(Text.Language) ?? Text["sheet.unknown"];
        answer.Detail = card.About is null ? card.Description : null;
        answer.Rows =
        [
            new AnswerRow(
                subject.Name,
                subject.ProgramId is null ? Line(publisher, card.Location) : publisher,
                subject.Memory > 0 ? Format.Size(subject.Memory) : "")
            {
                Initial = subject.Name[..1],
                Picture = subject.ProgramId is { } picture ? _pictures[picture] : null,
                ForAi = Line(subject.Name, publisher),
            },
        ];
        if (subject is { ProgramId: { } program, Memory: > 0 })
        {
            answer.Action = new AnswerAction(Text["answer.sheet"], new RelayCommand(() => _doors.Sheet(program)));
        }
    }

    private async Task<bool> TryFillOneProgramAsync(AnswerViewModel answer, AssistantReply reply)
    {
        if (answer.Typed is not { } question)
        {
            return false;
        }

        var named = reply.Subject is { } chosen ? [chosen] : ProgramNames.NamedIn(question, answer.Subjects);
        var name = named.Count > 0 ? named[0].Name : null;
        if (name is null && ProgramNames.KnownIn(question) is { } known)
        {
            name = known.Name;
            named = [.. answer.Subjects.Where(subject => subject.ProgramId is { } id
                && string.Equals(id[(id.LastIndexOf('\\') + 1)..], known.File, StringComparison.OrdinalIgnoreCase))];
        }

        if (name is null)
        {
            return false;
        }

        switch (Suitable(named, reply.Topic))
        {
            case []:
                answer.Headline = Text.Format(reply.Topic == AssistantTopic.Space ? "answer.space.one.unknown" : "answer.not.open", ("program", name));
                break;
            case [var only] when reply.Topic == AssistantTopic.Space:
                await FillSpaceOfAsync(answer, only);
                break;
            case [var only]:
                FillUseOf(answer, Running(only.ProgramId)!, reply.Topic);
                break;
            case var several:
                await FillChoicesAsync(answer, several);
                break;
        }

        return true;
    }

    private void FillUseOf(AnswerViewModel answer, ProgramUsage program, AssistantTopic topic)
    {
        var isMemory = topic == AssistantTopic.Memory;
        answer.Headline = isMemory
            ? Text.Format(
                "answer.memory.one",
                ("program", program.Name),
                ("used", Format.Size(program.MemoryBytes)),
                ("total", Format.Size(_doors.Pc()!.Snapshot.MemoryTotal)))
            : Text.Format("answer.processor.one", ("program", program.Name), ("percent", Format.SmallPercent(program.ProcessorPercent)));
        answer.Rows = [RowOf(program, isMemory ? Measure.Memory : Measure.Processor)];
        answer.Leader = ProgramRanking.Greediest(_doors.Pc()!.Programs, isMemory ? Measure.Memory : Measure.Processor, 1)[0].Id == program.Id ? program.Name : null;
        answer.Action = new AnswerAction(Text["home.all"], new RelayCommand(_doors.Programs));
    }

    private async Task FillSpaceOfAsync(AnswerViewModel answer, AiSubject subject)
    {
        var application = (await _disk.LookAsync(DiskFilter.Applications)).Items.FirstOrDefault(other => other.ApplicationId == subject.ApplicationId);
        answer.Headline = application is { Size: > 0 }
            ? Text.Format("answer.space.one", ("program", application.Name), ("size", Format.Size(application.Size)))
            : Text.Format("answer.space.one.unknown", ("program", application?.Name ?? subject.Name));
        var use = Running(subject.ProgramId) is { DiskBytesPerSecond: > 0 } program
            ? Text.Format("answer.space.one.use", ("speed", Format.Size((long)program.DiskBytesPerSecond)))
            : null;
        answer.Detail = application is { IsEstimated: true, Size: > 0 } ? $"{Text["answer.space.one.estimated"]} {use}".Trim() : use;
        answer.Action = new AnswerAction(Text["answer.space.one.action"], new RelayCommand(() => _doors.Disk(DiskFilter.Applications)));
    }

    private static string Line(string first, string? second) => second is null ? first : $"{first}, {second}";
}
