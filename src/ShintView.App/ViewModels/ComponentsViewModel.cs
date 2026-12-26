using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.Core.Hardware;
using ShintView.Core.Services;

namespace ShintView.App.ViewModels;

public sealed record PartFacts(string? Title, IReadOnlyList<DialogFact> Facts)
{
    public bool HasTitle => Title is not null;
}

public sealed partial class PartRow(PartKind kind) : ObservableObject
{
    public PartKind Kind { get; } = kind;

    public string Icon => Kind switch
    {
        PartKind.Drives => "Icon.Disk",
        PartKind.Screens => "Icon.Screen",
        _ => $"Icon.{Kind}",
    };

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    public partial string Sentence { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFacts))]
    public partial IReadOnlyList<PartFacts> Groups { get; set; } = [];

    [ObservableProperty]
    public partial bool IsOpen { get; set; }

    [ObservableProperty]
    public partial bool HasProblem { get; set; }

    public bool HasFacts => Groups.Count > 0;

    public bool IsRead { get; set; }

    public PcPart? Part { get; set; }

    public Task<PcPart?>? Reading { get; set; }

    [RelayCommand]
    private void Toggle() => IsOpen = !IsOpen;
}

public sealed partial class ComponentsViewModel : PageViewModel
{
    private static readonly TimeSpan MessageTime = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(20);

    private readonly IHardware _hardware;
    private Task _loading = Task.CompletedTask;

    public ComponentsViewModel(IHardware hardware)
    {
        _hardware = hardware;
        Rows = [.. Enum.GetValues<PartKind>().Select(kind => new PartRow(kind))];
        Describe();
        State = PageState.Ready;
    }

    public IReadOnlyList<PartRow> Rows { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CopyText))]
    public partial bool WasCopied { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CopyText))]
    public partial bool CopyFailed { get; private set; }

    [ObservableProperty]
    public partial bool CanCopy { get; private set; }

    public string CopyText => Text[WasCopied ? "components.copied" : CopyFailed ? "components.copy.failed" : "components.copy"];

    public string Sheet => string.Join("\n\n", Rows.Select(row => string.Join(
        '\n',
        [
            $"{row.Name}{Text["components.colon"]} {row.Sentence}",
            .. row.Groups.SelectMany(group => (string[])
            [
                .. group.HasTitle ? (string[])[$"  {group.Title}"] : [],
                .. group.Facts.Select(fact => $"  - {fact.Label}{Text["components.colon"]} {fact.Value}"),
            ]),
        ])));

    public async Task CopyAsync(Func<string, Task> copy)
    {
        try
        {
            await copy(Sheet);
            WasCopied = true;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            System.Diagnostics.Trace.TraceError("The sheet cannot be copied: {0}", error);
            CopyFailed = true;
        }

        await Task.Delay(MessageTime);
        WasCopied = false;
        CopyFailed = false;
    }

    public Task LoadAsync() => _loading.IsCompleted ? _loading = Task.WhenAll(Rows.Select(ReadAsync)) : _loading;

    protected override void OnLanguageChanged()
    {
        Describe();
        base.OnLanguageChanged();
    }

    private async Task ReadAsync(PartRow row)
    {
        try
        {
            if (row.Reading is not { IsCompleted: false })
            {
                row.Reading = _hardware.ReadAsync(row.Kind);
            }

            row.Part = await row.Reading.WaitAsync(LongestWait);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            System.Diagnostics.Trace.TraceError("{0} cannot be read: {1}", row.Kind, error);
            row.Part = null;
        }

        row.IsRead = true;
        PartText.Describe(row);
        CanCopy = Rows.All(other => other.IsRead);
    }

    private void Describe()
    {
        foreach (var row in Rows)
        {
            PartText.Describe(row);
        }
    }
}
