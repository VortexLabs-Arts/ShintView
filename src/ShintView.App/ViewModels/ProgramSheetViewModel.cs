using System.Windows.Input;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.App.Theme;
using ShintView.Core.Measures;
using ShintView.Core.Programs;
using ShintView.Core.Services;

namespace ShintView.App.ViewModels;

public sealed partial class ProgramSheetViewModel : ObservableObject
{
    private readonly ProgramCard _card;
    private readonly IBrowser _browser;
    private readonly Action _close;

    public ProgramSheetViewModel(
        ProgramUsage program, ProgramCard card, Bitmap? picture, IBrowser browser, Action close, ICommand closeProgram)
    {
        _card = card;
        _browser = browser;
        _close = close;
        Program = program;
        Picture = picture;
        CloseProgramCommand = closeProgram;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Facts))]
    public partial ProgramUsage Program { get; private set; }

    [ObservableProperty]
    public partial bool IsStillOpen { get; private set; } = true;

    public Bitmap? Picture { get; }

    public ICommand CloseProgramCommand { get; }

    public string Name => Program.Name;

    public string Initial => Name[..1];

    public bool IsKnown => _card.About is not null;

    public string About => _card.About?.In(Texts.Current.Language) ?? Texts.Current["sheet.unknown"];

    public bool HasSite => _card.Site is not null;

    public bool CanClose => Program.Lock == ProgramLock.None && IsStillOpen;

    public string? LockReason => ProgramsViewModel.LockReasonOf(Program.Lock);

    public bool HasLockReason => LockReason is not null;

    public IReadOnlyList<DialogFact> Facts
    {
        get
        {
            var format = Texts.Format;
            var text = Texts.Current;
            return
            [
                .. !IsKnown && _card.Description is { } description ? (DialogFact[])[new(text["sheet.description"], description)] : [],
                new(text["sheet.publisher"], _card.Publisher ?? text["sheet.publisher.unknown"]),
                new(text["sheet.location"], _card.Location ?? text["measure.unavailable"]),
                new(text["sheet.use"], IsStillOpen
                    ? text.Format(
                        "sheet.use.value",
                        ("processor", format.SmallPercent(Program.ProcessorPercent)),
                        ("memory", format.Size(Program.MemoryBytes)),
                        ("disk", format.Speed(Program.DiskBytesPerSecond)))
                    : text["sheet.use.closed"]),
            ];
        }
    }

    public void Refresh(IReadOnlyList<ProgramUsage> programs)
    {
        var program = programs.FirstOrDefault(other => other.Id == Program.Id);
        IsStillOpen = program is not null;
        Program = program ?? Program;
        OnPropertyChanged(nameof(Facts));
        OnPropertyChanged(nameof(CanClose));
    }

    [RelayCommand]
    private void Close() => _close();

    [RelayCommand]
    private void OpenSite()
    {
        if (_card.Site is { } site)
        {
            _browser.Open(site);
        }
    }
}
