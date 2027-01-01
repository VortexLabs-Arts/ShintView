using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.App.Theme;
using ShintView.Core.Programs;

namespace ShintView.App.ViewModels;

public sealed record DialogFact(string Label, string Value);

public sealed partial class DialogChoice(string name, string location, long? size, bool isChecked) : ObservableObject
{
    public string Name { get; } = PlainName.Of(name, int.MaxValue);

    public string Location { get; } = PlainName.Of(location, int.MaxValue);

    public long? Size { get; } = size;

    public string SizeText { get; } = size is { } known ? Texts.Format.Size(known) : "";

    public string? Reason { get; init; }

    public IRelayCommand? Show { get; init; }

    public string ShowLabel => Texts.Current.Format("leftovers.show.named", ("path", Location));

    public string? Warning { get; init; }

    [ObservableProperty]
    public partial bool IsChecked { get; set; } = isChecked;

    public override string ToString() =>
        string.Join(", ", new[] { Name, Size is null ? Location : SizeText, Reason, Warning }.Where(text => !string.IsNullOrEmpty(text)));
}

public enum CopyState
{
    None,
    Done,
    Failed,
}

public sealed partial class DialogViewModel(string title, string text, string confirm, string? cancel = null) : ObservableObject
{
    private readonly TaskCompletionSource<bool> _answer = new();
    private Func<bool>? _isLate;

    public string Title { get; } = title;

    public string Text { get; } = text;

    public string ConfirmText { get; } = confirm;

    public string? CancelText => IsExpired ? Texts.Current["dialog.close.short"] : cancel;

    public bool HasCancel => CancelText is not null;

    public IReadOnlyList<DialogFact> Facts { get; init; } = [];

    public bool HasFacts => Facts.Count > 0;

    public IReadOnlyList<DialogChoice> Choices
    {
        get;
        init
        {
            field = value;
            foreach (var choice in value)
            {
                choice.PropertyChanged += OnChoiceChanged;
            }
        }
    } = [];

    public bool HasChoices => Choices.Count > 0;

    public ApplicationPicker? Picker
    {
        get;
        init
        {
            field = value;
            value?.PropertyChanged += (_, _) => ConfirmCommand.NotifyCanExecuteChanged();
        }
    }

    public bool HasPicker => Picker is not null;

    public IReadOnlyList<DialogChoice> Checked => [.. Choices.Where(choice => choice.IsChecked)];

    public string ChoiceTotal => Texts.Current.Format(
        Choices.Any(choice => choice.Size is not null) ? "confirm.total" : "confirm.checked",
        ("checked", Texts.Format.Count(Checked.Count)),
        ("count", Texts.Format.Count(Choices.Count)),
        ("size", Texts.Format.Size(Checked.Sum(choice => choice.Size ?? 0))));

    public string? Warning { get; init; }

    public bool HasWarning => Warning is not null;

    public string? Excerpt { get; init; }

    public double Width => HasChoices || HasExcerpt ? 600 : 480;

    public bool HasExcerpt => Excerpt is not null;

    public bool ShowsConfirm => !HasExcerpt && !IsExpired;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CopyText))]
    public partial CopyState Copy { get; private set; }

    public string CopyText => Copy switch
    {
        CopyState.Done => Texts.Current["report.copied"],
        CopyState.Failed => Texts.Current["components.copy.failed"],
        _ => ConfirmText,
    };

    public async Task CopyAsync(Func<string, Task> copy)
    {
        try
        {
            await copy(Excerpt ?? "");
            Copy = CopyState.Done;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            System.Diagnostics.Trace.TraceError("The text cannot be copied: {0}", error);
            Copy = CopyState.Failed;
        }
    }

    public bool IsFromAssistant { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CancelText), nameof(HasCancel), nameof(ShowsConfirm))]
    [NotifyCanExecuteChangedFor(nameof(ConfirmCommand))]
    public partial bool IsExpired { get; private set; }

    public Task<bool> Answer => _answer.Task;

    public async Task ExpireAfterAsync(TimeSpan delay, TimeProvider clock)
    {
        // A timer stops while the PC sleeps, the date does not.
        var end = clock.GetUtcNow() + delay;
        _isLate = () => clock.GetUtcNow() >= end;
        await Task.WhenAny(Task.Delay(delay, clock), _answer.Task);
        Expire();
    }

    public void Expire() => IsExpired = !_answer.Task.IsCompleted;

    private bool CanConfirm() => !IsExpired && (!HasChoices || Choices.Any(choice => choice.IsChecked)) && Picker is null or { Selected: not null };

    [RelayCommand(CanExecute = nameof(CanConfirm))]
    private void Confirm()
    {
        if (_isLate?.Invoke() == true)
        {
            Expire();
        }

        if (CanConfirm())
        {
            _answer.TrySetResult(true);
        }
    }

    [RelayCommand]
    private void Cancel() => _answer.TrySetResult(false);

    private void OnChoiceChanged(object? sender, PropertyChangedEventArgs change)
    {
        OnPropertyChanged(nameof(ChoiceTotal));
        ConfirmCommand.NotifyCanExecuteChanged();
    }
}
