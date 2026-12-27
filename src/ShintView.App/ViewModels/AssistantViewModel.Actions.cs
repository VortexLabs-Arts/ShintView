using CommunityToolkit.Mvvm.Input;
using ShintView.App.Theme;
using ShintView.Core.Alerts;
using ShintView.Core.Assistant;
using ShintView.Core.Disk;
using ShintView.Core.Measures;
using ShintView.Core.Programs;
using ShintView.Core.Services;
using ShintView.Core.Settings;

namespace ShintView.App.ViewModels;

public sealed partial class AssistantViewModel
{
    private const int ManyItems = 100;
    private const long ManyBytes = 10L << 30;
    private const int ShortestInstallFolder = 3;
    private static readonly TimeSpan ConfirmationTime = TimeSpan.FromSeconds(60);

    private async Task<IReadOnlyList<AiSubject>> FindSubjectsAsync()
    {
        var subjects = new Dictionary<string, AiSubject>(StringComparer.CurrentCultureIgnoreCase);
        foreach (var program in _doors.Pc()?.Programs ?? [])
        {
            subjects.TryAdd(program.Name, new AiSubject(program.Name) { ProgramId = program.Id, Memory = program.MemoryBytes });
        }

        foreach (var entry in _programs.Startup is { } startup ? await startup.LoadAsync() : [])
        {
            var same = subjects.Values.FirstOrDefault(subject => subject.Startup is null && entry.ProgramId is { } id
                && string.Equals(subject.ProgramId, id, StringComparison.OrdinalIgnoreCase));
            var name = same?.Name ?? entry.Name;
            subjects[name] = (subjects.GetValueOrDefault(name) ?? new AiSubject(name) { ProgramId = entry.ProgramId }) with { Startup = entry };
        }

        var applications = (await _disk.LookAsync(DiskFilter.Applications)).Items;
        foreach (var application in applications)
        {
            var name = PlainName.Of(application.Name);
            if (subjects.GetValueOrDefault(name) is { ApplicationId: null } same)
            {
                subjects[name] = same with { ApplicationId = application.ApplicationId };
            }
            else
            {
                subjects[$"{name}|{application.ApplicationId}"] = new AiSubject(name) { ApplicationId = application.ApplicationId };
            }
        }

        foreach (var (key, subject) in subjects.Where(pair => pair.Value.ApplicationId is null).ToArray())
        {
            subjects[key] = subject with { ApplicationId = ApplicationOf(subject.ProgramId, applications) };
        }

        return [.. subjects.Values];
    }

    private static string? ApplicationOf(string? program, IReadOnlyList<FoundItem> applications) => program is null ? null : applications
        .Where(application => application.Location.Split('\\', StringSplitOptions.RemoveEmptyEntries).Length >= ShortestInstallFolder
            && FolderPath.IsSameOrInside(program, application.Location))
        .MaxBy(application => application.Location.Length)?.ApplicationId;

    private void FillPast(AnswerViewModel answer)
    {
        var past = _doors.Past();
        answer.Headline = past.Count switch
        {
            0 => past.Nothing,
            1 => Text["answer.past.one"],
            var count => Text.Format("answer.past", ("count", Format.Count(count))),
        };
        answer.Rows = [.. past.Slowdowns.Select(row => new AnswerRow(row.Title, row.Programs, ""))];
    }

    private async Task<ProgramCard> ReadCardAsync(AiSubject subject) =>
        subject.ProgramId is { } id ? await _services.Cards.ReadAsync(id) : new ProgramCard(subject.Startup?.Publisher, null);

    private static string? WarningOf(AiSubject subject, ProgramCard card) =>
        SecuritySoftware.IsVpn(subject, card) ? Text["startup.caution.vpn"] : null;

    private async Task FillCardAsync(AnswerViewModel answer, AiSubject subject)
    {
        var card = await ReadCardAsync(subject);
        answer.Headline = card.About?.In(Text.Language) ?? Text["sheet.unknown"];
        answer.Detail = card.About is null ? card.Description : null;
        answer.Rows =
        [
            new AnswerRow(subject.Name, ProgramSheetViewModel.PublisherOf(card), subject.Memory > 0 ? Format.Size(subject.Memory) : "")
            {
                Initial = subject.Name[..1],
                Picture = subject.ProgramId is { } picture ? _pictures[picture] : null,
            },
        ];
        if (subject is { ProgramId: { } program, Memory: > 0 })
        {
            answer.Action = new AnswerAction(Text["answer.sheet"], new RelayCommand(() => _doors.Sheet(program)));
        }
    }

    private void FillSearch(AnswerViewModel answer, AssistantReply reply)
    {
        var isRecycling = reply.Topic == AssistantTopic.Recycle;
        var search = reply.Files is { } files && (!isRecycling || files is not { Category: null, IsOld: false, Name: null })
            ? files
            : new FileSearch(null, IsOld: true, null);
        var now = DateTime.UtcNow;
        var items = _disk.Tree is { } tree ? search.In(tree, now, item => !isRecycling || !DiskViewModel.IsLocked(item)) : [];
        var size = Format.Size(items.Sum(item => item.Size));
        answer.Rows = [.. items.Take(ShownItems).Select(item => DescribeFile(item, DiskFilter.LargeAndOld))];
        answer.Headline = items.Count switch
        {
            0 => Text["answer.files.none"],
            1 => Text.Format("answer.files.one", ("size", size)),
            _ => Text.Format("answer.files", ("count", Format.Count(items.Count)), ("size", size)),
        };
        answer.Detail = items.Count switch
        {
            0 => Text.Format("answer.files.none.detail", ("disk", _disk.PreparedDrive?.Name ?? "")),
            FileSearch.MostFiles => Text.Format("answer.files.most", ("count", Format.Count(items.Count))),
            _ when isRecycling => Text["answer.old.detail.short"],
            _ => null,
        };
        if (isRecycling && items.Count > 0)
        {
            var isChecked = items is [var only] && search.IsNamedBy(answer.Typed, only) && search.In(_disk.Tree!, now).Count == 1;
            answer.MainAction = new AnswerAction(Text["answer.old.action"], new AsyncRelayCommand(() => RecycleAsync(answer, items, isChecked)));
        }
    }

    private async Task FillBinAsync(AnswerViewModel answer)
    {
        await _disk.RefreshBinAsync();
        answer.Headline = _disk.BinText;
        answer.Detail = Text["answer.bin.detail"];
        answer.Action = new AnswerAction(Text["bin.open"], new RelayCommand(_services.Bin.Open));
    }

    private async Task FillScanAsync(AnswerViewModel answer)
    {
        if (!answer.HasScanned)
        {
            answer.State = AnswerState.Scanning;
            await _disk.PrepareAsync();
            answer.HasScanned = true;
        }

        FillSpace(answer);
    }

    private void FillReadingEverything(AnswerViewModel answer)
    {
        answer.Headline = Text["answer.everything"];
        answer.MainAction = new AnswerAction(Text["disk.protected.confirm"], new AsyncRelayCommand(async () =>
        {
            if (!await _disk.ReadProtectedAsync(async dialog =>
            {
                var isAccepted = await ConfirmAsync(answer, dialog);
                answer.State = isAccepted ? AnswerState.Scanning : answer.State;
                return isAccepted;
            }))
            {
                answer.State = AnswerState.Ready;
                return;
            }

            _journal.Add(new AcceptedAction(DateTime.Now, AcceptedKind.ReadEverything, _disk.PreparedDrive?.Name ?? ""));
            Finish(answer, "");
            FillSpace(answer);
        }));
    }

    private void FillClosing(AnswerViewModel answer, AiSubject subject)
    {
        if (Running(subject.ProgramId) is not { } program)
        {
            answer.Headline = Text.Format("answer.close.missing", ("program", subject.Name));
            answer.Action = new AnswerAction(Text["home.all"], new RelayCommand(_doors.Programs));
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
            Text.Format("programs.close.named", ("program", program.Name)), new AsyncRelayCommand(() => CloseAsync(answer, subject, program)));
    }

    private async Task FillUninstallAsync(AnswerViewModel answer, AiSubject subject)
    {
        var applications = subject.ApplicationId is null ? [] : (await _disk.LookAsync(DiskFilter.Applications)).Items;
        if (applications.FirstOrDefault(other => other.ApplicationId == subject.ApplicationId) is not { } application)
        {
            answer.Headline = Text.Format("answer.uninstall.missing", ("program", subject.Name));
            answer.Detail = Text["uninstall.failed.text"];
            return;
        }

        var warning = WarningOf(subject, await ReadCardAsync(subject));
        answer.Headline = Text.Format("answer.uninstall", ("program", application.Name));
        answer.Detail = Text["uninstall.text"];
        answer.MainAction = new AnswerAction(Text.Format("answer.uninstall.action", ("program", application.Name)), new AsyncRelayCommand(async () =>
        {
            if (await _disk.UninstallAsync(application, dialog => ConfirmAsync(answer, dialog), warning))
            {
                _journal.Add(new AcceptedAction(DateTime.Now, AcceptedKind.Uninstalled, application.Name));
                Finish(answer, Text.Format("answer.uninstall.done", ("program", application.Name)));
            }
        }));
    }

    private async Task FillStartupChangeAsync(AnswerViewModel answer, AiSubject subject, bool isWanted)
    {
        var startup = _programs.Startup;
        var entries = startup is null ? [] : await startup.LoadAsync();
        if (startup is null or { IsFailed: true })
        {
            ShowUnreadStartup(answer);
            return;
        }

        if (entries.FirstOrDefault(other => other.Id == subject.Startup?.Id) is not { } entry)
        {
            answer.Headline = Text.Format("answer.startup.missing", ("program", subject.Name));
            answer.Action = new AnswerAction(Text["answer.startup.action"], new RelayCommand(_doors.Startup));
            return;
        }

        answer.Headline = Text.Format(entry.IsEnabled ? "answer.startup.is.on" : "answer.startup.is.off", ("program", entry.Name));
        if (entry.IsEnabled == isWanted)
        {
            return;
        }

        if (entry.IsManagedByWindows)
        {
            answer.Detail = Text["answer.startup.managed"];
            answer.MainAction = new AnswerAction(Text["startup.settings"], startup.OpenWindowsSettingsCommand) { LeavesShintView = true };
            return;
        }

        answer.MainAction = new AnswerAction(
            Text.Format(isWanted ? "startup.start.named" : "startup.stop.named", ("program", entry.Name)), new AsyncRelayCommand(async () =>
            {
                if (await startup.ChangeAsync(entry, dialog => ConfirmAsync(answer, dialog), confirmsEverything: true))
                {
                    Finish(answer, Text.Format(isWanted ? "answer.startup.is.on" : "answer.startup.is.off", ("program", entry.Name)));
                }
            }));
    }

    private void ShowUnreadStartup(AnswerViewModel answer)
    {
        answer.Headline = Text["startup.failed.title"];
        answer.Detail = Text["startup.failed.text"];
        answer.Action = _programs.Startup is { } startup ? new AnswerAction(Text["startup.settings"], startup.OpenWindowsSettingsCommand) : null;
    }

    private void FillSetting(AnswerViewModel answer, AiSetting setting)
    {
        var name = Text[setting switch
        {
            AiSetting.Light => "answer.setting.light",
            AiSetting.Dark => "answer.setting.dark",
            AiSetting.SoundsOn => "answer.setting.sounds.on",
            AiSetting.SoundsOff => "answer.setting.sounds.off",
            AiSetting.WidgetOn => "answer.setting.widget.on",
            _ => "answer.setting.widget.off",
        }];
        answer.Headline = name;
        answer.MainAction = new AnswerAction(Text["answer.setting.action"], new AsyncRelayCommand(async () =>
        {
            if (await ConfirmAsync(answer, new DialogViewModel(
                Text["confirm.setting.title"], name, Text["answer.setting.action"], Text["dialog.cancel"])))
            {
                Apply(setting);
                _journal.Add(new AcceptedAction(DateTime.Now, AcceptedKind.Setting, name));
                Finish(answer, Text.Format("answer.setting.done", ("setting", name)));
            }
        }));
    }

    private void Apply(AiSetting setting)
    {
        switch (setting)
        {
            case AiSetting.Light:
                _preferences.Appearance = Appearance.Light;
                break;
            case AiSetting.Dark:
                _preferences.Appearance = Appearance.Dark;
                break;
            case AiSetting.SoundsOn or AiSetting.SoundsOff:
                _preferences.Quiet = setting == AiSetting.SoundsOn ? Quiet.Off : Quiet.Always;
                break;
            default:
                _preferences.ShowsWidget = setting == AiSetting.WidgetOn;
                break;
        }
    }

    private static void Finish(AnswerViewModel answer, string headline)
    {
        answer.IsDone = true;
        answer.Headline = headline;
        answer.Detail = null;
        answer.Source = null;
        answer.MainAction = null;
        answer.Rows = [];
        answer.State = AnswerState.Ready;
    }

    private ProgramUsage? Running(string? programId) =>
        _doors.Pc()?.Programs.FirstOrDefault(program => string.Equals(program.Id, programId, StringComparison.OrdinalIgnoreCase));

    private Task<bool> ConfirmAsync(AnswerViewModel answer, DialogViewModel dialog)
    {
        dialog.IsFromAssistant = answer.Typed is not null;
        _ = dialog.ExpireAfterAsync(ConfirmationTime, _services.Clock);
        return _ask(dialog);
    }

    private async Task CloseAsync(AnswerViewModel answer, AiSubject subject, ProgramUsage program)
    {
        var card = await _services.Cards.ReadAsync(program.Id);
        if (!await ConfirmAsync(answer, new DialogViewModel(
            Text.Format("confirm.close.title", ("program", program.Name)),
            Text["confirm.close.text"],
            Text.Format("programs.close.named", ("program", program.Name)),
            Text["dialog.cancel"])
        {
            Warning = WarningOf(subject, card),
            Facts =
            [
                new(Text["sheet.publisher"], ProgramSheetViewModel.PublisherOf(card)),
                .. card.Location is { } location ? (DialogFact[])[new(Text["sheet.location"], location)] : [],
                new(Text["column.memory"], Format.Size(program.MemoryBytes)),
            ],
        }))
        {
            return;
        }

        if (Running(program.Id) is not { Lock: ProgramLock.None })
        {
            Finish(answer, Text["answer.refused"]);
            return;
        }

        var isClosed = await _programs.CloseAsync(program, dialog => ConfirmAsync(answer, dialog), CancellationToken.None);
        if (isClosed)
        {
            _journal.Add(new AcceptedAction(DateTime.Now, AcceptedKind.Closed, program.Name));
        }

        Finish(answer, Text.Format(isClosed ? "answer.close.done" : "answer.close.open", ("program", program.Name)));
    }

    private async Task RecycleAsync(AnswerViewModel answer, IReadOnlyList<FoundItem> items, bool isChecked)
    {
        DialogChoice[] choices = [.. items.Select(item => new DialogChoice(item.Name, item.Location, item.Size, isChecked))];
        var dialog = new DialogViewModel(
            Text["confirm.recycle.title"], Text["confirm.recycle.text"], Text["recycle.confirm"], Text["dialog.cancel"])
        {
            Choices = choices,
        };
        if (!await ConfirmAsync(answer, dialog))
        {
            return;
        }

        var chosen = items.Where((_, index) => choices[index].IsChecked).ToArray();
        var size = chosen.Sum(item => item.Size);
        if ((chosen.Length > ManyItems || size > ManyBytes) && !await ConfirmAsync(answer, new DialogViewModel(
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

        Finish(answer, moved.Count == 0 ? Text["recycle.refused.title"] : Text.Format(
            "answer.recycled", ("count", Format.Count(moved.Count)), ("size", Format.Size(moved.Sum(item => item.Size)))));
        answer.Rows = [.. moved.Take(ShownItems).Select(item => DescribeFile(item, DiskFilter.LargeAndOld))];
        answer.Detail = moved.Count < chosen.Length
            ? Text.Format("answer.recycled.partly", ("count", Format.Count(chosen.Length - moved.Count)))
            : Text["answer.recycled.detail"];
        answer.Action = new AnswerAction(Text["bin.open"], new RelayCommand(_services.Bin.Open));
    }
}
