using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.App.Theme;
using ShintView.Core.Alerts;
using ShintView.Core.Assistant;
using ShintView.Core.Disk;
using ShintView.Core.Measures;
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

public sealed record AssistantDoors(Action<DiskFilter> Disk, Action Programs, Action Startup, Action<string> Sheet);

public sealed record JournalRow(string Time, string Text);

public sealed partial class AssistantViewModel : PageViewModel
{
    public const int LongestQuestion = 300;
    private const int ShownPrograms = 3;
    private const int ShownItems = 5;
    private const int ShownStartup = 8;
    private const int LongestHistory = 20;
    private const int ManyItems = 100;
    private const long ManyBytes = 10L << 30;
    private static readonly TimeSpan ConfirmationTime = TimeSpan.FromSeconds(60);

    private readonly AssistantServices _services;
    private readonly DiskViewModel _disk;
    private readonly ProgramsViewModel _programs;
    private readonly ProgramPictures _pictures;
    private readonly Func<PcReading?> _pc;
    private readonly Func<DialogViewModel, Task<bool>> _ask;
    private readonly AssistantDoors _doors;
    private readonly ObservableCollection<AcceptedAction> _journal;
    private CancellationTokenSource? _thinking;

    public AssistantViewModel(
        AssistantServices services,
        DiskViewModel disk,
        ProgramsViewModel programs,
        ProgramPictures pictures,
        Func<PcReading?> pc,
        Func<DialogViewModel, Task<bool>> ask,
        AssistantDoors doors,
        ObservableCollection<AcceptedAction> journal)
    {
        _services = services;
        _disk = disk;
        _programs = programs;
        _pictures = pictures;
        _pc = pc;
        _ask = ask;
        _doors = doors;
        _journal = journal;
        Choice = new AiChoiceViewModel(services, ask, ReadMemory, Connect, journal.Add);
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

    public IReadOnlyList<ReadyQuestion> Questions => ReadyQuestion.All;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsQuestions), nameof(ShowsAnswer), nameof(ShowsChoice), nameof(ShowsJournal), nameof(ShowsField))]
    public partial AssistantScreen Screen { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsConnected), nameof(ConnectedText), nameof(ShowsField), nameof(ShowsInvitation))]
    public partial LocalModel? Model { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLost), nameof(ShowsInvitation), nameof(LostText))]
    public partial LocalModel? Lost { get; private set; }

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
        await Choice.SearchAsync();
        if (Model is { } model && Choice.Cards.All(card => card.Model.Id != model.Id || !card.IsUsable))
        {
            Lost = model;
            Model = null;
            Choice.Connected = null;
        }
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
            shown.Translate();
            _ = FillAsync(shown);
        }

        base.OnLanguageChanged();
    }

    private (long Total, long Free) ReadMemory() => _pc() is { } pc
        ? (pc.Snapshot.MemoryTotal, pc.Snapshot.MemoryTotal - pc.Snapshot.MemoryUsed)
        : (long.MaxValue, long.MaxValue);

    private void Connect(LocalModel model)
    {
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
                    _ => "journal.installed",
                },
                ("name", action.Name),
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
        Remember(answer);
        Answer = answer;
        Screen = AssistantScreen.Answer;
        var isNew = answer.Reply is null;
        if (isNew && !await ThinkAsync(answer))
        {
            return;
        }

        await FillAsync(answer);
        if (isNew && answer is { State: AnswerState.Ready, Reply.Topic: AssistantTopic.Recycle or AssistantTopic.CloseProgram, MainAction: { } action })
        {
            action.Command.Execute(null);
        }
    }

    private async Task<bool> ThinkAsync(AnswerViewModel answer)
    {
        if (Model is not { } model)
        {
            answer.State = AnswerState.Failed;
            return false;
        }

        using var thinking = new CancellationTokenSource();
        _thinking = thinking;
        answer.State = AnswerState.Thinking;
        try
        {
            answer.Reply = await _services.Ai.AskAsync(model, answer.Question, thinking.Token);
        }
        catch (OperationCanceledException)
        {
            if (Answer == answer)
            {
                Screen = AssistantScreen.Questions;
                Answer = null;
            }

            return false;
        }
        finally
        {
            if (_thinking == thinking)
            {
                _thinking = null;
            }
        }

        answer.State = answer.Reply is null ? AnswerState.Failed : answer.State;
        return answer.Reply is not null;
    }

    private async Task FillAsync(AnswerViewModel answer)
    {
        if (answer.IsDone || answer.Reply is not { } reply)
        {
            return;
        }

        if (reply.Topic is AssistantTopic.Space or AssistantTopic.OldFiles or AssistantTopic.Duplicates or AssistantTopic.Growth or AssistantTopic.Recycle
            && _disk.Tree is null)
        {
            answer.State = AnswerState.NeedsScan;
            OnPropertyChanged(nameof(ScanAdvice));
            return;
        }

        answer.Action = null;
        answer.MainAction = null;
        answer.Detail = null;
        answer.Rows = [];
        switch (reply.Topic)
        {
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
            case AssistantTopic.OldFiles or AssistantTopic.Recycle:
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
                FillClosing(answer, reply.Items);
                break;
            default:
                answer.Headline = Text["answer.offtopic"];
                answer.Detail = Text["answer.offtopic.detail"];
                break;
        }

        answer.Headline = reply.Sentence ?? answer.Headline;
        answer.Source = reply.Sentence is not null ? Text["answer.source.ai"]
            : reply.WasSentenceRemoved ? Text["answer.source.removed"]
            : null;
        answer.State = AnswerState.Ready;
    }

    private void FillSlowness(AnswerViewModel answer)
    {
        if (_pc() is not { } pc)
        {
            return;
        }

        var diagnosis = DiagnosisText.From(pc.Verdict.Main, pc.Snapshot);
        answer.Headline = diagnosis.Title;
        answer.Detail = $"{diagnosis.Cause} {diagnosis.Advice}";
        if (pc.Verdict.Main.Cause == Measure.Disk)
        {
            answer.Action = new AnswerAction(Text["home.action.disk"], new RelayCommand(() => _doors.Disk(DiskFilter.Everything)));
            return;
        }

        answer.Rows = RowsOf(pc, pc.Verdict.Main.Cause ?? Measure.Memory);
        answer.Action = new AnswerAction(Text["home.action.programs"], new RelayCommand(_doors.Programs));
    }

    private void FillPrograms(AnswerViewModel answer, Measure measure)
    {
        if (_pc() is not { } pc || ProgramRanking.Greediest(pc.Programs, measure, ShownPrograms) is not [var first, ..] greediest)
        {
            return;
        }

        var isMemory = measure == Measure.Memory;
        answer.Headline = isMemory
            ? Text.Format(
                "answer.memory",
                ("program", first.Name),
                ("used", Format.Size(first.MemoryBytes)),
                ("total", Format.Size(pc.Snapshot.MemoryTotal)))
            : first.ProcessorPercent < 5
                ? Text["answer.processor.quiet"]
                : Text.Format("answer.processor", ("program", first.Name), ("percent", Format.Percent(first.ProcessorPercent)));
        answer.Detail = Text.Format(
            HasAi(greediest) ? "answer.programs.with.ai" : "answer.programs",
            ("count", Format.Count(greediest.Count)),
            ("used", isMemory
                ? Format.Size(greediest.Sum(program => program.MemoryBytes))
                : Format.SmallPercent(greediest.Sum(program => program.ProcessorPercent))),
            ("measure", Text[isMemory ? "answer.of.memory" : "answer.of.processor"]));
        answer.Rows = RowsOf(pc, measure);
        answer.Action = new AnswerAction(Text["home.all"], new RelayCommand(_doors.Programs));
    }

    private bool HasAi(IEnumerable<ProgramUsage> programs) => IsConnected && programs.Any(program => AiPrograms.Includes(program.Id));

    private AnswerRow[] RowsOf(PcReading pc, Measure measure)
    {
        var greediest = ProgramRanking.Greediest(pc.Programs, measure, ShownPrograms);
        return
        [
            .. greediest.Select(program => new AnswerRow(
                program.Name,
                IsConnected && AiPrograms.Includes(program.Id) ? Text["answer.your.ai"] : null,
                measure == Measure.Processor ? Format.SmallPercent(program.ProcessorPercent) : Format.Size(program.MemoryBytes))
            {
                Initial = program.Name[..1],
                Picture = _pictures[program.Id],
                Open = OpenSheetCommand,
                Target = program.Id,
            }),
        ];
    }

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
        answer.Rows = [.. items.Take(ShownItems).Select(item => DescribeFile(item, filter))];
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
                var removable = items.Where(item => !DiskViewModel.IsLocked(item)).ToArray();
                if (removable.Length > 0)
                {
                    var asked = answer.Reply?.Topic == AssistantTopic.Recycle ? answer.Reply.Items : [];
                    answer.MainAction = new AnswerAction(
                        Text["answer.old.action"], new AsyncRelayCommand(() => RecycleAsync(answer, removable, asked)));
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
    }

    private static AnswerRow DescribeFile(FoundItem item, DiskFilter filter) => new(
        item.Name,
        filter == DiskFilter.LargeAndOld && item.Modified is { } date
            ? Text.Format("answer.old.row", ("date", Format.Date(date)), ("location", item.Location))
            : item.Location,
        item.Growth is { } growth ? $"+{Format.Size(growth)}" : Format.Size(item.Size))
    {
        Icon = filter == DiskFilter.Grown ? "Icon.Folder" : "Icon.File",
    };

    private async Task FillStartupAsync(AnswerViewModel answer)
    {
        var entries = _programs.Startup is { } startup ? await startup.LoadAsync() : [];
        var active = entries.Where(entry => entry.IsEnabled).ToArray();
        answer.Headline = active.Length switch
        {
            0 => Text["answer.startup.none"],
            1 => Text["answer.startup.one"],
            _ => Text.Format("answer.startup", ("count", Format.Count(active.Length))),
        };
        answer.Detail = active.Length > 0 ? Text["answer.startup.detail"] : null;
        answer.Rows =
        [
            .. active.Take(ShownStartup).Select(entry => new AnswerRow(entry.Name, null, entry.Publisher ?? "")
            {
                Initial = entry.Name[..1],
                Picture = entry.ProgramId is { } id ? _pictures[id] : null,
            }),
        ];
        answer.Action = new AnswerAction(Text["answer.startup.action"], new RelayCommand(_doors.Startup));
    }

    private void FillClosing(AnswerViewModel answer, IReadOnlyList<int> items)
    {
        if (_pc() is not { } pc || items is not [var number] || pc.Programs.ElementAtOrDefault(number - 1) is not { } program)
        {
            answer.Headline = Text["answer.refused"];
            return;
        }

        answer.Rows =
        [
            new AnswerRow(program.Name, null, Format.Size(program.MemoryBytes))
            {
                Initial = program.Name[..1],
                Picture = _pictures[program.Id],
                Open = OpenSheetCommand,
                Target = program.Id,
            },
        ];
        if (ProgramsViewModel.LockReasonOf(program.Lock) is { } reason)
        {
            answer.Headline = Text.Format("answer.close.locked", ("program", program.Name));
            answer.Detail = reason;
            return;
        }

        answer.Headline = Text.Format("answer.close", ("program", program.Name));
        answer.Detail = Text["answer.close.detail"];
        answer.MainAction = new AnswerAction(
            Text.Format("programs.close.named", ("program", program.Name)), new AsyncRelayCommand(() => CloseAsync(answer, program)));
    }

    private Task<bool> ConfirmAsync(DialogViewModel dialog)
    {
        _ = dialog.ExpireAfterAsync(ConfirmationTime, TimeProvider.System);
        return _ask(dialog);
    }

    private async Task CloseAsync(AnswerViewModel answer, ProgramUsage program)
    {
        if (!await ConfirmAsync(new DialogViewModel(
            Text.Format("confirm.close.title", ("program", program.Name)),
            Text["confirm.close.text"],
            Text.Format("programs.close.named", ("program", program.Name)),
            Text["dialog.cancel"])
        {
            IsFromAssistant = answer.Typed is not null,
            Facts =
            [
                new(Text["sheet.publisher"], ProgramSheetViewModel.PublisherOf(await _services.Cards.ReadAsync(program.Id))),
                new(Text["column.memory"], Format.Size(program.MemoryBytes)),
            ],
        }))
        {
            return;
        }

        _journal.Add(new AcceptedAction(DateTime.Now, AcceptedKind.Closed, program.Name));
        var isClosed = await _programs.CloseAsync(program, CancellationToken.None);
        answer.IsDone = true;
        answer.Headline = Text.Format(isClosed ? "answer.close.done" : "answer.close.open", ("program", program.Name));
        answer.Detail = null;
        answer.Source = null;
        answer.MainAction = null;
        answer.Rows = [];
    }

    private async Task RecycleAsync(AnswerViewModel answer, IReadOnlyList<FoundItem> items, IReadOnlyList<int> asked)
    {
        DialogChoice[] choices =
        [
            .. items.Select((item, index) => new DialogChoice(item.Name, item.Location, item.Size, asked.Contains(index + 1))),
        ];
        var dialog = new DialogViewModel(
            Text["confirm.recycle.title"], Text["confirm.recycle.text"], Text["recycle.confirm"], Text["dialog.cancel"])
        {
            Choices = choices,
            IsFromAssistant = answer.Typed is not null,
        };
        if (!await ConfirmAsync(dialog))
        {
            return;
        }

        var chosen = items.Where((_, index) => choices[index].IsChecked).ToArray();
        var size = chosen.Sum(item => item.Size);
        if ((chosen.Length > ManyItems || size > ManyBytes) && !await ConfirmAsync(new DialogViewModel(
            Text.Format("confirm.many.title", ("size", Format.Size(size))),
            Text.Format("confirm.many.text", ("count", Format.Count(chosen.Length))),
            Text["recycle.confirm"],
            Text["dialog.cancel"])))
        {
            return;
        }

        answer.State = AnswerState.Searching;
        var moved = await _disk.RecycleAsync(chosen);
        foreach (var item in moved)
        {
            _journal.Add(new AcceptedAction(DateTime.Now, AcceptedKind.Recycled, item.Name, item.Size));
        }

        answer.IsDone = true;
        answer.Rows = [.. moved.Take(ShownItems).Select(item => DescribeFile(item, DiskFilter.LargeAndOld))];
        answer.Headline = moved.Count == 0 ? Text["recycle.refused.title"] : Text.Format(
            "answer.recycled", ("count", Format.Count(moved.Count)), ("size", Format.Size(moved.Sum(item => item.Size))));
        answer.Detail = moved.Count < chosen.Length
            ? Text.Format("answer.recycled.partly", ("count", Format.Count(chosen.Length - moved.Count)))
            : Text["answer.recycled.detail"];
        answer.Source = null;
        answer.MainAction = null;
        answer.Action = new AnswerAction(Text["bin.open"], new RelayCommand(_services.Bin.Open));
        answer.State = AnswerState.Ready;
    }

    private bool CanAsk() => Typed.Trim().Length > 0;

    [RelayCommand(CanExecute = nameof(CanAsk))]
    private Task AskAsync()
    {
        var question = Typed.Trim();
        Typed = "";
        return ShowAsync(new AnswerViewModel(question.Length > LongestQuestion ? question[..LongestQuestion] : question, null));
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task AskQuestionAsync(ReadyQuestion question) => AskReadyAsync(question.Topic);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ShowEarlierAsync(AnswerViewModel answer) => ShowAsync(answer);

    [RelayCommand]
    private Task RetryAsync() => Answer is { } answer ? ShowAsync(answer) : Task.CompletedTask;

    [RelayCommand]
    private void StopThinking() => _thinking?.Cancel();

    [RelayCommand]
    private async Task ScanAsync()
    {
        if (Answer is not { } answer)
        {
            return;
        }

        answer.State = AnswerState.Scanning;
        if (await _disk.PrepareAsync())
        {
            await FillAsync(answer);
        }
        else
        {
            answer.State = AnswerState.NeedsScan;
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
        Model = null;
        Choice.Connected = null;
    }

    [RelayCommand]
    private void ForgetLost() => Lost = null;
}
