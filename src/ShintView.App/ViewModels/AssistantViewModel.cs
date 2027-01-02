using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.App.Theme;
using ShintView.Core.Alerts;
using ShintView.Core.Assistant;
using ShintView.Core.Disk;
using ShintView.Core.Hardware;
using ShintView.Core.Measures;
using ShintView.Core.Programs;
using ShintView.Core.Services;

namespace ShintView.App.ViewModels;

public enum AssistantScreen
{
    Questions,
    Answer,
    Choice,
    Journal,
}

public sealed record PcReading(SystemSnapshot Snapshot, Verdict Verdict, IReadOnlyList<ProgramUsage> Programs);

public sealed record PastReading(int Count, IReadOnlyList<SlowdownRow> Slowdowns, string Nothing);

public sealed record AssistantDoors(
    Func<PcReading?> Pc,
    Func<PastReading> Past,
    Action<DiskFilter> Disk,
    Action Programs,
    Action Startup,
    Action Installed,
    Action<string> Sheet,
    ComponentsViewModel Components,
    Action OpenComponents,
    PastViewModel? Changes,
    Action OpenChanges,
    Action Updates,
    Func<Task<long>> Graphics);

public sealed record JournalRow(string Time, string Text);

public sealed partial class AssistantViewModel : PageViewModel
{
    public const int LongestQuestion = 300;
    private const int ShownPrograms = 3;
    private const int QuietProcessor = 5;
    private const int BusyProcessor = 25;
    private const int ShownItems = 5;
    private const int ShownStartup = 8;
    private const int LongestHistory = 20;
    private const int LongestRowForAi = 160;
    private static readonly CheckKind[] SlowingChecks =
    [
        CheckKind.DriveHealth, CheckKind.WindowsDrive, CheckKind.MemoryModules, CheckKind.MemorySpeed, CheckKind.Power, CheckKind.Restart, CheckKind.Update,
    ];

    private static readonly TimeSpan ModelStays = TimeSpan.FromMinutes(2);

    private readonly AssistantServices _services;
    private readonly DiskViewModel _disk;
    private readonly ProgramsViewModel _programs;
    private readonly ProgramPictures _pictures;
    private readonly Preferences _preferences;
    private readonly Func<DialogViewModel, Task<bool>> _ask;
    private readonly AssistantDoors _doors;
    private readonly ObservableCollection<AcceptedAction> _journal;
    private CancellationTokenSource? _thinking;
    private DateTime _lastUse;

    public AssistantViewModel(
        AssistantServices services,
        DiskViewModel disk,
        ProgramsViewModel programs,
        ProgramPictures pictures,
        Preferences preferences,
        Func<DialogViewModel, Task<bool>> ask,
        AssistantDoors doors,
        ObservableCollection<AcceptedAction> journal)
    {
        _services = services;
        _disk = disk;
        _programs = programs;
        _pictures = pictures;
        _preferences = preferences;
        _ask = ask;
        _doors = doors;
        _journal = journal;
        Choice = new AiChoiceViewModel(services, ask, ReadMemory, doors.Graphics, Connect, journal.Add);
        Choice.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName is nameof(AiChoiceViewModel.IsSearching))
            {
                RefreshInvitation();
            }
        };
        disk.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName is nameof(DiskViewModel.ProgressText))
            {
                OnPropertyChanged(nameof(ScanText));
                OnPropertyChanged(nameof(ScanPercent));
            }
        };
        journal.CollectionChanged += (_, _) => RefreshJournal();
        State = PageState.Ready;
        RefreshInvitation();
    }

    public AiChoiceViewModel Choice { get; }

    public bool IsShown { get; set; }

    public IReadOnlyList<ReadyQuestion> Questions => ReadyQuestion.All;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsQuestions), nameof(ShowsAnswer), nameof(ShowsChoice), nameof(ShowsJournal), nameof(ShowsField))]
    public partial AssistantScreen Screen { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsConnected), nameof(ConnectedText), nameof(ShowsField), nameof(ShowsInvitation))]
    public partial LocalModel? Model { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLost), nameof(ShowsInvitation), nameof(LostText))]
    public partial ChosenAi? Lost { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AskCommand))]
    public partial string Typed { get; set; } = "";

    [ObservableProperty]
    public partial AnswerViewModel? Answer { get; private set; }

    [ObservableProperty]
    public partial string Invitation { get; private set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasJournal))]
    public partial IReadOnlyList<JournalRow> Journal { get; private set; } = [];

    public ObservableCollection<AnswerViewModel> Earlier { get; } = [];

    public bool HasEarlier => Earlier.Count > 0;

    public bool ShowsQuestions => Screen == AssistantScreen.Questions;

    public bool ShowsAnswer => Screen == AssistantScreen.Answer;

    public bool ShowsChoice => Screen == AssistantScreen.Choice;

    public bool ShowsJournal => Screen == AssistantScreen.Journal;

    public bool IsConnected => Model is not null;

    public bool ShowsField => IsConnected && Screen is AssistantScreen.Questions or AssistantScreen.Answer && IsConnected;

    public bool ShowsInvitation => !IsConnected && !HasLost;

    public string ConnectedText => Text.Format("assistant.connected", ("name", Model?.Name ?? ""));

    public bool HasLost => Lost is not null;

    public string LostText => Text.Format("assistant.lost", ("name", Lost?.Name ?? ""));

    public bool HasJournal => Journal.Count > 0;

    public string ScanText => _disk.ProgressText;

    public double ScanPercent => _disk.ProgressPercent;

    public string ScanAdvice => _disk.PreparedDrive is { } drive ? Text.Format("answer.scan.text", ("disk", drive.Name)) : "";

    public async Task OpenAsync()
    {
        if (_preferences.ChosenAi?.Address is { } address && Choice.Address.Length == 0)
        {
            Choice.Address = address;
        }

        await Choice.SearchAsync();
        if (_preferences.ChosenAi is not { } chosen)
        {
            return;
        }

        Model = Choice.Cards.FirstOrDefault(card => card.IsUsable && chosen.Is(card.Model))?.Model;
        Lost = Model is null ? chosen : null;
        Choice.Connected = Model;
    }

    public Task AskReadyAsync(AssistantTopic topic) => ShowAsync(new AnswerViewModel(null, topic));

    protected override void OnLanguageChanged()
    {
        RefreshInvitation();
        RefreshJournal();
        foreach (var answer in Earlier)
        {
            answer.Translate();
        }

        if (Answer is { State: AnswerState.Ready } shown)
        {
            foreach (var part in shown.Parts.Where(part => part.State == AnswerState.Ready).ToArray())
            {
                part.Sentence = AiSentence.None;
                part.Translate();
                _ = FillAsync(part);
            }
        }

        base.OnLanguageChanged();
    }

    private (long Total, long Free) ReadMemory() => _doors.Pc() is { } pc
        ? (pc.Snapshot.MemoryTotal, pc.Snapshot.MemoryTotal - pc.Snapshot.MemoryUsed)
        : (long.MaxValue, long.MaxValue);

    private void Connect(LocalModel model)
    {
        if (Model is { } previous && previous.Id != model.Id)
        {
            _ = _services.Ai.ReleaseAsync(previous);
        }

        _preferences.ChosenAi = new ChosenAi(model.Software, model.Id, model.Name) { Address = model.Address?.OriginalString };
        _lastUse = DateTime.UtcNow;
        Lost = null;
        Model = model;
        Screen = AssistantScreen.Questions;
    }

    private void RefreshInvitation() => Invitation = Choice.IsSearching
        ? Text["assistant.invite.searching"]
        : Choice.UsableCount switch
        {
            0 when Choice.HasOnlyClosedSoftware => Text["assistant.invite.closed"],
            0 => Text["assistant.invite.none"],
            1 => Text["assistant.invite.one"],
            var count => Text.Format("assistant.invite.many", ("count", Format.Count(count))),
        };

    private void RefreshJournal() => Journal =
    [
        .. _journal.Reverse().Select(action => new JournalRow(
            Format.Moment(action.Time),
            Text.Format(
                action.Kind switch
                {
                    AcceptedKind.Recycled => "journal.recycled",
                    AcceptedKind.Closed => "journal.closed",
                    AcceptedKind.StartupOff => "journal.startup.off",
                    AcceptedKind.StartupOn => "journal.startup.on",
                    AcceptedKind.StartupAdded => "journal.startup.added",
                    AcceptedKind.Uninstalled => "journal.uninstalled",
                    AcceptedKind.Setting => "journal.setting",
                    AcceptedKind.ReadEverything => "journal.everything",
                    _ => "journal.installed",
                },
                ("name", PlainName.Of(action.Name)),
                ("size", Format.Size(action.Size ?? 0))))),
    ];

    private void Remember(AnswerViewModel answer)
    {
        if (Answer is { } previous && previous != answer && !Earlier.Contains(previous))
        {
            Earlier.Insert(0, previous);
        }

        Earlier.Remove(answer);
        while (Earlier.Count > LongestHistory)
        {
            Earlier.RemoveAt(Earlier.Count - 1);
        }

        OnPropertyChanged(nameof(HasEarlier));
    }

    private async Task ShowAsync(AnswerViewModel answer)
    {
        _thinking?.Cancel();
        _thinking = null;
        Remember(answer);
        Answer = answer;
        Screen = AssistantScreen.Answer;
        var hasNew = false;
        for (var place = 0; Answer == answer && answer.PartAt(place) is { } part; place++)
        {
            var isNew = part.Reply is null;
            hasNew |= isNew;
            if (isNew && !await ThinkAsync(part))
            {
                continue;
            }

            await FillAsync(part);
            if (isNew)
            {
                await SayAsync(part);
            }
        }

        // The confirmation would hide the other answers: it comes last.
        if (hasNew && Answer == answer && answer.Parts.FirstOrDefault(part => part.Reply?.ActsOnThePc == true) is { } acting)
        {
            Propose(acting);
        }
    }

    private async Task FinishAsync(AnswerViewModel answer)
    {
        if (_thinking is not null)
        {
            return;
        }

        if (answer.Reply?.ActsOnThePc == true)
        {
            Propose(answer);
        }
        else
        {
            await SayAsync(answer);
        }
    }

    private bool IsOnScreen(AnswerViewModel answer) => Answer?.Parts.Contains(answer) == true;

    private void Propose(AnswerViewModel answer)
    {
        if (IsShown && ShowsAnswer && IsOnScreen(answer) && answer is { WasProposed: false, State: AnswerState.Ready, MainAction: { LeavesShintView: false } action })
        {
            answer.WasProposed = true;
            action.Command.Execute(null);
        }
    }

    // One question leads to one action at most, and the first one wins.
    private bool ComesAfterAnAction(AnswerViewModel answer) => answer.Reply?.ActsOnThePc == true
        && Answer?.Parts.TakeWhile(part => part != answer).Any(part => part.Reply?.ActsOnThePc == true) == true && IsOnScreen(answer);

    private async Task<bool> ThinkAsync(AnswerViewModel answer)
    {
        if (Model is not { } model)
        {
            answer.State = AnswerState.Failed;
            return false;
        }

        answer.State = AnswerState.Thinking;
        var isAnswered = false;
        using var thinking = new CancellationTokenSource();
        _thinking = thinking;
        try
        {
            if (DateTime.UtcNow - _lastUse > ModelStays && !await Choice.AcceptsMemoryAsync(model))
            {
                ShowQuestions();
                return false;
            }

            answer.Subjects = await FindSubjectsAsync();
            var question = new AiQuestion(answer.Question, Text.Language, answer.Subjects);
            answer.Reply = await _services.Ai.AskAsync(model, question, thinking.Token);
            isAnswered = answer.Reply is not null;
        }
        catch (OperationCanceledException)
        {
            if (Answer == answer)
            {
                Screen = AssistantScreen.Questions;
                Answer = null;
            }
            else
            {
                Answer?.Next.Remove(answer);
            }

            return false;
        }
        finally
        {
            _lastUse = DateTime.UtcNow;
            answer.State = isAnswered ? answer.State : AnswerState.Failed;
            if (_thinking == thinking)
            {
                _thinking = null;
            }
        }

        return isAnswered;
    }

    private async Task FillAsync(AnswerViewModel answer)
    {
        if (answer.IsDone || answer.Reply is not { } reply)
        {
            return;
        }

        var isRefused = ComesAfterAnAction(answer);
        if (!isRefused && _disk.Tree is null && reply.Topic is AssistantTopic.Space or AssistantTopic.Files or AssistantTopic.OldFiles or AssistantTopic.Duplicates
            or AssistantTopic.Growth or AssistantTopic.Recycle or AssistantTopic.Uninstall or AssistantTopic.Scan
            || (_disk.Tree is null && reply is { Topic: AssistantTopic.Explain, Subject: null }))
        {
            answer.State = AnswerState.NeedsScan;
            OnPropertyChanged(nameof(ScanAdvice));
            return;
        }

        answer.Action = null;
        answer.MainAction = null;
        answer.Detail = null;
        answer.Note = null;
        answer.Rows = [];
        answer.Close = [];
        answer.Sheet = null;
        answer.Searching = Text["answer.searching"];
        answer.State = answer.State == AnswerState.Thinking ? AnswerState.Searching : answer.State;
        answer.Leader = null;
        answer.Culprit = null;
        answer.ExplainsCause = false;
        answer.AsksToChoose = false;
        if (reply.Topic == AssistantTopic.Growth && answer.Typed is { } typed
            && Suitable(ProgramNames.NamedIn(typed, answer.Subjects), AssistantTopic.Space).Length > 0)
        {
            answer.Reply = reply = reply with { Topic = AssistantTopic.Space };
        }

        var candidates = isRefused ? [] : CandidatesFor(answer, reply);
        if (candidates is [var only] && only != reply.Subject)
        {
            answer.Reply = reply = reply with { Subject = only };
        }

        switch (reply.Topic)
        {
            case var _ when isRefused:
                answer.Headline = Text["answer.one.action"];
                answer.Detail = Text["answer.one.action.detail"];
                break;
            case var _ when reply is { NeedsSubject: true, Subject: null }:
                answer.Headline = Text["answer.refused"];
                break;
            case var _ when candidates.Length > 1:
                await FillChoicesAsync(answer, candidates);
                break;
            case AssistantTopic.CloseProgram when Running(reply.Subject!.ProgramId) is { Lock: not ProgramLock.None }:
                FillClosing(answer, reply.Subject!);
                break;
            case var _ when reply is { ActsOnThePc: true, Subject: { } subject } && await IsSecurityAsync(subject):
            case AssistantTopic.Security:
                answer.Headline = Text["answer.security"];
                answer.Detail = Text["answer.security.detail"];
                break;
            case AssistantTopic.PastSlowness:
                FillPast(answer);
                break;
            case AssistantTopic.Explain:
                await FillCardAsync(answer, reply.Subject!);
                break;
            case AssistantTopic.Files or AssistantTopic.Recycle:
                FillSearch(answer, reply);
                break;
            case AssistantTopic.Bin:
                await FillBinAsync(answer);
                break;
            case AssistantTopic.Scan:
                await FillScanAsync(answer);
                break;
            case AssistantTopic.ReadEverything:
                FillReadingEverything(answer);
                break;
            case AssistantTopic.Uninstall:
                await FillUninstallAsync(answer, reply.Subject!);
                break;
            case AssistantTopic.StartupOn or AssistantTopic.StartupOff:
                await FillStartupChangeAsync(answer, reply.Subject!, reply.Topic == AssistantTopic.StartupOn);
                break;
            case AssistantTopic.Setting:
                FillSetting(answer, reply.Setting ?? default);
                break;
            case AssistantTopic.Memory or AssistantTopic.Processor or AssistantTopic.Space when await TryFillOneProgramAsync(answer, reply):
                break;
            case AssistantTopic.Slowness:
                FillSlowness(answer);
                break;
            case AssistantTopic.Memory:
                FillPrograms(answer, Measure.Memory);
                break;
            case AssistantTopic.Processor:
                FillPrograms(answer, Measure.Processor);
                break;
            case AssistantTopic.Space:
                FillSpace(answer);
                break;
            case AssistantTopic.OldFiles:
                await FillFilesAsync(answer, DiskFilter.LargeAndOld);
                break;
            case AssistantTopic.Duplicates:
                await FillFilesAsync(answer, DiskFilter.Duplicates);
                break;
            case AssistantTopic.Growth:
                await FillFilesAsync(answer, DiskFilter.Grown);
                break;
            case AssistantTopic.Startup:
                await FillStartupAsync(answer);
                break;
            case AssistantTopic.CloseProgram:
                FillClosing(answer, reply.Subject!);
                break;
            case AssistantTopic.Components:
                await FillComponentsAsync(answer);
                break;
            case AssistantTopic.SecurityCheck:
                await FillSecurityCheckAsync(answer);
                break;
            case AssistantTopic.FreeSpace:
                await FillFreeSpaceAsync(answer);
                break;
            case AssistantTopic.Changes when _doors.Changes is { } changes:
                await FillChangesAsync(answer, changes);
                break;
            case AssistantTopic.Updates when _programs.Software is { } software:
                FillUpdates(answer, software);
                break;
            case AssistantTopic.Applications:
                await FillApplicationsAsync(answer);
                break;
            case AssistantTopic.AiInUse when Model is { } model:
                FillAiInUse(answer, model);
                break;
            case AssistantTopic.Unsure:
                answer.Headline = Text["answer.unsure"];
                answer.Detail = Text["answer.unsure.detail"];
                answer.Close = ReadyQuestion.CloseTo(answer.Question);
                break;
            default:
                if (answer.IsAPart)
                {
                    answer.Headline = Text["answer.part.missing"];
                    break;
                }

                answer.Headline = Text["answer.offtopic"];
                answer.Detail = Text["answer.offtopic.detail"];
                answer.Close = ReadyQuestion.CloseTo(answer.Question);
                break;
        }

        answer.State = AnswerState.Ready;
    }

    private async Task SayAsync(AnswerViewModel answer)
    {
        if (Model is not { } model || !IsOnScreen(answer) || answer is not { State: AnswerState.Ready, AsksToChoose: false, Reply: { ActsOnThePc: false } reply }
            || reply.Topic is AssistantTopic.OffTopic or AssistantTopic.Unsure or AssistantTopic.Security or AssistantTopic.Scan
                or AssistantTopic.Components or AssistantTopic.FreeSpace or AssistantTopic.SecurityCheck or AssistantTopic.Changes or AssistantTopic.Updates
                or AssistantTopic.Applications or AssistantTopic.AiInUse)
        {
            return;
        }

        using var thinking = new CancellationTokenSource();
        _thinking = thinking;
        answer.State = AnswerState.Writing;
        try
        {
            var facts = new AiFacts(answer.Headline, answer.Detail, [.. answer.Rows.Select(row => PlainName.Of(row.ForAi ?? $"{row}", LongestRowForAi))])
            {
                Names = [.. answer.Rows.Select(row => row.Name)],
                Leader = answer.Leader,
                Culprit = answer.Culprit,
                ExplainsCause = answer.ExplainsCause,
            };
            answer.Sentence = await _services.Ai.SayAsync(model, reply, facts, thinking.Token);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            answer.State = AnswerState.Ready;
            _lastUse = DateTime.UtcNow;
            if (_thinking == thinking)
            {
                _thinking = null;
            }
        }
    }

    private void FillSlowness(AnswerViewModel answer)
    {
        if (_doors.Pc() is not { } pc)
        {
            answer.Headline = Text["answer.measuring"];
            return;
        }

        var diagnosis = DiagnosisText.From(pc.Verdict.Main, pc.Snapshot);
        answer.Headline = diagnosis.Title;
        answer.Detail = $"{diagnosis.Cause} {diagnosis.Advice}";
        answer.ExplainsCause = pc.Verdict.Main.Cause is not null;
        answer.Note = _doors.Components.Analysis is { } analysis ? NoteOf(analysis) : null;
        if (pc.Verdict.Main.Cause == Measure.Disk)
        {
            answer.Action = new AnswerAction(Text["home.action.disk"], new RelayCommand(() => _doors.Disk(DiskFilter.Everything)));
            return;
        }

        var measure = pc.Verdict.Main.Cause ?? Measure.Memory;
        answer.Rows = RowsOf(ProgramRanking.Greediest(pc.Programs, measure, ShownPrograms), measure);
        answer.Leader = answer.Rows is [var first, ..] ? first.Name : null;
        answer.Culprit = pc.Verdict.Main.Program?.Name;
        answer.Action = new AnswerAction(Text["home.action.programs"], new RelayCommand(_doors.Programs));
    }

    private static string? NoteOf(ComponentsAnalysis analysis)
    {
        var slowing = PcChecks.Of(analysis).Where(check => check.Result == CheckResult.Watch && SlowingChecks.Contains(check.Kind)).ToArray();
        return slowing.Length == 0 ? null : string.Join(
            '\n',
            [
                $"{CheckText.Date(analysis)}{Text["components.colon"]}",
                .. slowing.Select(check => $"{CheckText.NameOf(check, analysis)}{Text["components.colon"]} {CheckText.FindingOf(check, analysis)}"),
            ]);
    }

    private void FillPrograms(AnswerViewModel answer, Measure measure)
    {
        if (_doors.Pc() is not { } pc || ProgramRanking.Greediest(pc.Programs, measure, ShownFor(answer, ShownPrograms)) is not [var first, ..] greediest)
        {
            answer.Headline = Text["answer.measuring"];
            return;
        }

        var isMemory = measure == Measure.Memory;
        answer.Leader = isMemory || first.ProcessorPercent >= QuietProcessor ? first.Name : null;
        answer.Headline = isMemory
            ? Text.Format(
                "answer.memory",
                ("program", first.Name),
                ("used", Format.Size(first.MemoryBytes)),
                ("total", Format.Size(pc.Snapshot.MemoryTotal)))
            : first.ProcessorPercent >= QuietProcessor
                ? Text.Format("answer.processor", ("program", first.Name), ("percent", Format.Percent(first.ProcessorPercent)))
                : pc.Snapshot.ProcessorPercent < BusyProcessor
                    ? Text["answer.processor.quiet"]
                    : Text.Format("answer.processor.spread", ("percent", Format.Percent(pc.Snapshot.ProcessorPercent)));
        var together = greediest.Count == 1 ? null : Text.Format(
            HasAi(greediest) ? "answer.programs.with.ai" : "answer.programs",
            ("count", Format.Count(greediest.Count)),
            ("used", isMemory
                ? Format.Size(greediest.Sum(program => program.MemoryBytes))
                : Format.SmallPercent(greediest.Sum(program => program.ProcessorPercent))),
            ("measure", Text[isMemory ? "answer.of.memory" : "answer.of.processor"]));
        answer.Detail = Together(together, LimitNoteOf(answer, greediest.Count));
        answer.Note = isMemory
            ? Text.Format("answer.memory.total", ("used", Format.Size(pc.Snapshot.MemoryUsed)), ("total", Format.Size(pc.Snapshot.MemoryTotal)), ("percent", Format.Percent(pc.Snapshot.MemoryPercent)))
            : Text.Format("answer.processor.total", ("percent", Format.Percent(pc.Snapshot.ProcessorPercent)));
        answer.Rows = RowsOf(greediest, measure);
        answer.Action = new AnswerAction(Text["home.all"], new RelayCommand(_doors.Programs));
    }

    private bool HasAi(IEnumerable<ProgramUsage> programs) => IsConnected && programs.Any(program => AiPrograms.Includes(program.Id));

    private AnswerRow[] RowsOf(IEnumerable<ProgramUsage> programs, Measure measure) => [.. programs.Select(program => RowOf(program, measure))];

    // The number written by the user comes before the one of the AI.
    private static int? AskedIn(AnswerViewModel answer) => (answer.Typed is { } question ? RequestedCount.In(question) : null) ?? answer.Reply?.Count;

    private static int ShownFor(AnswerViewModel answer, int usual) => Math.Min(AskedIn(answer) ?? usual, RequestedCount.Most);

    private static string? LimitNoteOf(AnswerViewModel answer, int shown) =>
        AskedIn(answer) is not { } asked || asked <= shown ? null
            : shown == RequestedCount.Most ? Text.Format("answer.count.most", ("count", Format.Count(shown)))
            : Text[shown == 1 ? "answer.count.less.one" : "answer.count.less"];

    // The title gives the total: the number of rows under it is said too.
    private static string? CountNoteOf(AnswerViewModel answer, int total) => AskedIn(answer) is not null && answer.Rows.Count is > 0 and var shown && shown < total
        ? LimitNoteOf(answer, shown) ?? (shown == 1 ? Text["answer.count.first.one"] : Text.Format("answer.count.first", ("count", Format.Count(shown))))
        : answer.Rows.Count > 0 ? LimitNoteOf(answer, answer.Rows.Count) : null;

    private static string? Together(params string?[] sentences) => sentences.OfType<string>().ToArray() is { Length: > 0 } said ? string.Join(' ', said) : null;

    private AnswerRow RowOf(ProgramUsage program, Measure measure) => new(
        program.Name,
        IsConnected && AiPrograms.Includes(program.Id) ? Text["answer.your.ai"] : null,
        measure == Measure.Processor ? Format.SmallPercent(program.ProcessorPercent) : Format.Size(program.MemoryBytes))
    {
        Initial = program.Name[..1],
        Picture = _pictures[program.Id],
        Open = OpenSheetCommand,
        Target = program.Id,
    };

    private void FillSpace(AnswerViewModel answer)
    {
        if (_disk.Tree is not { } tree || DiskFinder.ByCategory(tree) is not [var first, ..] categories)
        {
            return;
        }

        var whole = categories.Sum(found => found.Size);
        answer.Headline = Text.Format(SpaceKey(first.Category), ("size", Format.Size(first.Size)));
        answer.Detail = Text.Format("answer.space.detail", ("disk", _disk.PreparedDrive?.Name ?? ""));
        answer.Rows =
        [
            .. categories.Take(ShownItems).Select(found => new AnswerRow(
                InitialCapital(Text[DiskViewModel.CategoryKey(found.Category)]), null, Format.Size(found.Size)) { Percent = 100.0 * found.Size / whole }),
        ];
        answer.Leader = answer.Rows[0].Name;
        answer.Action = new AnswerAction(Text["answer.space.action"], new RelayCommand(() => _doors.Disk(DiskFilter.Everything)));
    }

    private static string SpaceKey(FileCategory category) => category switch
    {
        FileCategory.Games => "answer.space.games",
        FileCategory.Videos => "answer.space.videos",
        FileCategory.Images => "answer.space.images",
        FileCategory.Applications => "answer.space.applications",
        FileCategory.Documents => "answer.space.documents",
        FileCategory.Archives => "answer.space.archives",
        FileCategory.System => "answer.space.system",
        _ => "answer.space.other",
    };

    private static string InitialCapital(string text) => $"{char.ToUpper(text[0], Text.Culture)}{text[1..]}";

    private async Task FillFilesAsync(AnswerViewModel answer, DiskFilter filter)
    {
        answer.State = AnswerState.Searching;
        var found = await _disk.LookAsync(filter);
        var items = found.Items;
        answer.Rows = [.. items.Take(ShownFor(answer, ShownItems)).Select(item => DescribeFile(item, filter))];
        answer.Leader = filter != DiskFilter.Duplicates && answer.Rows is [var first, ..] ? first.Name : null;
        var total = Format.Size(filter == DiskFilter.Duplicates
            ? items.Where(item => item.Copy is { Number: > 1 }).Sum(item => item.Size)
            : items.Sum(item => item.Growth ?? item.Size));
        var count = Format.Count(items.Count);
        switch (filter)
        {
            case DiskFilter.LargeAndOld when items.Count > 0:
                answer.Headline = Text.Format("answer.old", ("count", count), ("size", total));
                answer.Detail = Text["answer.old.detail"];
                answer.Action = new AnswerAction(Text["answer.all"], new RelayCommand(() => _doors.Disk(filter)));
                var removable = items.Where(item => !_disk.IsLocked(item)).ToArray();
                if (removable.Length > 0)
                {
                    answer.MainAction = new AnswerAction(
                        Text["answer.old.action"], new AsyncRelayCommand(() => RecycleAsync(answer, removable, isChecked: false)));
                }

                break;
            case DiskFilter.LargeAndOld:
                answer.Headline = Text["answer.old.none"];
                break;
            case DiskFilter.Duplicates when items.Count > 0:
                answer.Headline = Text.Format("answer.duplicates", ("size", total));
                answer.Detail = Text["answer.duplicates.detail"];
                answer.Action = new AnswerAction(Text["answer.duplicates.action"], new RelayCommand(() => _doors.Disk(filter)));
                break;
            case DiskFilter.Duplicates:
                answer.Headline = Text["answer.duplicates.none"];
                break;
            case DiskFilter.Grown when items.Count > 0:
                answer.Headline = Text.Format(
                    "answer.growth", ("name", items[0].Name), ("size", Format.Size(items[0].Growth ?? 0)), ("date", Format.Date(found.ComparedWith ?? default)));
                answer.Action = new AnswerAction(Text["answer.all"], new RelayCommand(() => _doors.Disk(filter)));
                break;
            default:
                answer.Headline = Text[found.ComparedWith is null ? "answer.growth.unknown" : "answer.growth.none"];
                break;
        }

        answer.Detail = Together(answer.Detail, CountNoteOf(answer, items.Count));
    }

    private static AnswerRow DescribeFile(FoundItem item, DiskFilter filter) => new(
        PlainName.Of(item.Name, int.MaxValue),
        filter == DiskFilter.LargeAndOld && item.Modified is { } date
            ? Text.Format("answer.old.row", ("date", Format.Date(date)), ("location", item.Location))
            : item.Location,
        item.Growth is { } growth ? $"+{Format.Size(growth)}" : Format.Size(item.Size))
    {
        Icon = filter == DiskFilter.Grown ? "Icon.Folder" : "Icon.File",
        ForAi = string.Join(", ", new[]
        {
            PlainName.Of(item.Name),
            item.Modified is { } modified ? Format.Date(modified) : null,
            Format.Size(item.Growth ?? item.Size),
        }.OfType<string>()),
    };

    private async Task FillStartupAsync(AnswerViewModel answer)
    {
        var entries = _programs.Startup is { } startup ? await startup.LoadAsync() : [];
        if (_programs.Startup is null or { IsFailed: true })
        {
            ShowUnreadStartup(answer);
            return;
        }

        var active = entries.Where(entry => entry.IsEnabled).ToArray();
        answer.Headline = active.Length switch
        {
            0 => Text["answer.startup.none"],
            1 => Text["answer.startup.one"],
            _ => Text.Format("answer.startup", ("count", Format.Count(active.Length))),
        };
        answer.Rows =
        [
            .. active.Take(ShownFor(answer, ShownStartup)).Select(entry => new AnswerRow(entry.Name, null, entry.Publisher ?? "")
            {
                Initial = entry.Name[..1],
                Picture = entry.ProgramId is { } id ? _pictures[id] : null,
            }),
        ];
        answer.Detail = active.Length > 0 ? Together(Text["answer.startup.detail"], CountNoteOf(answer, active.Length)) : null;
        answer.Note = entries.Where(entry => !entry.IsEnabled).Select(entry => entry.Name).ToArray() is { Length: > 0 } off
            ? Text.Format("answer.startup.off", ("names", string.Join(", ", off)))
            : null;
        answer.Action = new AnswerAction(Text["answer.startup.action"], new RelayCommand(_doors.Startup));
    }

    private bool CanAsk() => Typed.Trim().Length > 0;

    [RelayCommand(CanExecute = nameof(CanAsk))]
    private Task AskAsync()
    {
        var question = Typed.Trim();
        Typed = "";
        question = question.Length > LongestQuestion ? question[..LongestQuestion] : question;
        var requests = QuestionParts.Of(question);
        if (requests.Count == 1)
        {
            return ShowAsync(new AnswerViewModel(question, null));
        }

        return ShowAsync(new AnswerViewModel(requests[0], null)
        {
            Whole = question,
            IsAPart = true,
            Waiting = new(requests.Take(QuestionParts.Most).Skip(1).Select(request => new AnswerViewModel(request, null) { IsAPart = true })),
            Left = [.. requests.Skip(QuestionParts.Most)],
        });
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task AskQuestionAsync(ReadyQuestion question) => AskReadyAsync(question.Topic);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ShowEarlierAsync(AnswerViewModel answer) => ShowAsync(answer);

    [RelayCommand]
    private Task RetryAsync() => Answer is { } answer ? ShowAsync(answer) : Task.CompletedTask;

    [RelayCommand]
    private void StopThinking()
    {
        Answer?.Waiting.Clear();
        _thinking?.Cancel();
    }

    [RelayCommand]
    private async Task ScanAsync(AnswerViewModel? asked)
    {
        if ((asked ?? Answer) is not { } answer || Answer is not { } shown)
        {
            return;
        }

        answer.State = AnswerState.Scanning;
        if (!await _disk.PrepareAsync())
        {
            answer.State = AnswerState.NeedsScan;
            return;
        }

        foreach (var part in shown.Parts.Where(part => part == answer || part.State == AnswerState.NeedsScan).ToArray())
        {
            await FindAgainAsync(part);
            await FillAsync(part);
            await FinishAsync(part);
        }
    }

    [RelayCommand]
    private void StopScan() => _disk.StopCommand.Execute(null);

    [RelayCommand]
    private void OpenSheet(string programId) => _doors.Sheet(programId);

    [RelayCommand]
    private void ShowQuestions()
    {
        _thinking?.Cancel();
        if (Answer is { } answer && Screen == AssistantScreen.Answer)
        {
            Answer = null;
            if (answer.State == AnswerState.Ready)
            {
                Earlier.Insert(0, answer);
                OnPropertyChanged(nameof(HasEarlier));
            }
        }

        Screen = AssistantScreen.Questions;
    }

    [RelayCommand]
    private void ChooseAi() => Screen = AssistantScreen.Choice;

    [RelayCommand]
    private void ShowJournal() => Screen = AssistantScreen.Journal;

    [RelayCommand]
    private void ClearJournal() => _journal.Clear();

    [RelayCommand]
    private void Disconnect()
    {
        _thinking?.Cancel();
        if (Model is { } model)
        {
            _ = _services.Ai.ReleaseAsync(model);
        }

        _preferences.ChosenAi = null;
        Model = null;
        Choice.Connected = null;
    }

    [RelayCommand]
    private void ForgetLost()
    {
        _preferences.ChosenAi = null;
        Lost = null;
    }
}
