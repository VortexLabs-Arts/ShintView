using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ShintView.App.ViewModels;

public sealed record DialogFact(string Label, string Value);

public sealed partial class DialogViewModel(string title, string text, string confirm, string? cancel = null) : ObservableObject
{
    private readonly TaskCompletionSource<bool> _answer = new();

    public string Title { get; } = title;

    public string Text { get; } = text;

    public string ConfirmText { get; } = confirm;

    public string? CancelText { get; } = cancel;

    public bool HasCancel => CancelText is not null;

    public IReadOnlyList<DialogFact> Facts { get; init; } = [];

    public bool HasFacts => Facts.Count > 0;

    public Task<bool> Answer => _answer.Task;

    [RelayCommand]
    private void Confirm() => _answer.TrySetResult(true);

    [RelayCommand]
    private void Cancel() => _answer.TrySetResult(false);
}
