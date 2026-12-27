using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.Core.Alerts;
using ShintView.Core.Hardware;
using ShintView.Core.Services;

namespace ShintView.App.ViewModels;

public sealed record CheckGroup(string Title, IReadOnlyList<CheckRow> Rows);

public sealed partial class CheckStep(PartKind kind) : ObservableObject
{
    public PartKind Kind { get; } = kind;

    public string Name => PartText.NameOf(Kind);

    [ObservableProperty]
    public partial bool IsDone { get; set; }

    public void Translate() => OnPropertyChanged(nameof(Name));
}

public sealed partial class CheckRow(PcCheck check, ComponentsAnalysis analysis, IWindowsPages pages) : ObservableObject
{
    private readonly WindowsPage? _page = CheckText.PageOf(check.Kind);

    public CheckKind Kind => check.Kind;

    public CheckResult Result => check.Result;

    public AlertLevel Level => check.Level;

    public bool IsKnown => Result != CheckResult.Unknown;

    public bool CanToggle => Result != CheckResult.Watch;

    public string Name { get; } = CheckText.NameOf(check, analysis);

    public string Finding { get; } = CheckText.FindingOf(check, analysis);

    public string Why { get; } = CheckText.WhyOf(check);

    public string Todo { get; } = CheckText.TodoOf(check);

    public bool HasPage => _page is not null;

    [ObservableProperty]
    public partial bool IsOpen { get; set; } = check.Result == CheckResult.Watch;

    [RelayCommand]
    private void Toggle() => IsOpen = !IsOpen;

    [RelayCommand]
    private void OpenPage()
    {
        if (_page is { } page)
        {
            pages.Open(page);
        }
    }
}
