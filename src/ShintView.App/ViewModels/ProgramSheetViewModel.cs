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
    private readonly string? _programId;
    private readonly ProgramCard _card;
    private readonly IBrowser _browser;
    private readonly Action _close;

    public ProgramSheetViewModel(
        string? programId,
        string name,
        ProgramUsage? program,
        ProgramCard card,
        Bitmap? picture,
        IBrowser browser,
        Action close,
        ICommand closeProgram)
    {
        _programId = programId;
        Name = name;
        _card = card;
        _browser = browser;
        _close = close;
        Program = program;
        Picture = picture;
        CloseProgramCommand = closeProgram;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Facts), nameof(CanClose), nameof(LockReason), nameof(HasLockReason))]
    public partial ProgramUsage? Program { get; private set; }

    public Bitmap? Picture { get; }

    public ICommand CloseProgramCommand { get; }

    public string Name { get; }

    public string Initial => Name[..1];

    public bool IsKnown => _card.About is not null;

    public string About => _card.About?.In(Texts.Current.Language) ?? Texts.Current["sheet.unknown"];

    public bool HasSite => _card.Site is not null;

    public bool CanClose => Program?.Lock == ProgramLock.None;

    public string? LockReason => Program is { } program ? ProgramsViewModel.LockReasonOf(program.Lock) : null;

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
                new(text["sheet.publisher"], PublisherOf(_card)),
                new(text["sheet.location"], _card.Location ?? text["measure.unavailable"]),
                new(text["sheet.use"], Program is { } program
                    ? text.Format(
                        "sheet.use.value",
                        ("processor", format.SmallPercent(program.ProcessorPercent)),
                        ("memory", format.Size(program.MemoryBytes)),
                        ("disk", format.Speed(program.DiskBytesPerSecond)))
                    : text["sheet.use.closed"]),
            ];
        }
    }

    public static string PublisherOf(ProgramCard card) => card switch
    {
        { Publisher: null } => Texts.Current["sheet.publisher.unknown"],
        { IsPublisherSure: false } => Texts.Current.Format("sheet.publisher.unsure", ("publisher", PlainName.Of(card.Publisher))),
        _ => PlainName.Of(card.Publisher),
    };

    public void Refresh(IReadOnlyList<ProgramUsage> programs) =>
        Program = programs.FirstOrDefault(program => string.Equals(program.Id, _programId, StringComparison.OrdinalIgnoreCase));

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
