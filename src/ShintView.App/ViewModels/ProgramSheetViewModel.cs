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
    private IReadOnlyList<ProgramUsage> _programs = [];

    public ProgramSheetViewModel(
        string? programId,
        string name,
        IReadOnlyList<ProgramUsage> programs,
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
        Refresh(programs);
        Picture = picture;
        CloseProgramCommand = closeProgram;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanClose), nameof(LockReason), nameof(HasLockReason))]
    public partial ProgramUsage? Program { get; private set; }

    public Bitmap? Picture { get; }

    public FoundItem? Application { get; init; }

    public IReadOnlyList<FoundItem> Applications { get; init; } = [];

    public bool HasSeveralFiles => Application is not null;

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
            var text = Texts.Current;
            return
            [
                .. !IsKnown && _card.Description is { } description ? (DialogFact[])[new(text["sheet.description"], description)] : [],
                new(text["sheet.publisher"], PublisherOf(_card)),
                new(text["sheet.location"], _card.Location ?? text["measure.unavailable"]),
                .. Application is { } application ? VersionFacts.Of(application, Applications, _programs) : [],
                .. _programId is null && Application is { } installed ? FactsOf(installed) : [UseOf(Program)],
            ];
        }
    }

    private static DialogFact[] FactsOf(FoundItem application) =>
    [
        new(Texts.Current["column.size"], application.Size > 0 ? Texts.Format.Size(application.Size) : Texts.Current["disk.size.unknown"]),
        .. application.Modified is { } date ? (DialogFact[])[new(Texts.Current["column.installed"], Texts.Format.Date(date))] : [],
    ];

    private static DialogFact UseOf(ProgramUsage? usage) => new(Texts.Current["sheet.use"], usage is { } program
        ? Texts.Current.Format(
            "sheet.use.value",
            ("processor", Texts.Format.SmallPercent(program.ProcessorPercent)),
            ("memory", Texts.Format.Size(program.MemoryBytes)),
            ("disk", Texts.Format.Speed(program.DiskBytesPerSecond)))
        : Texts.Current["sheet.use.closed"]);

    public static string PublisherOf(ProgramCard card) => card switch
    {
        { Publisher: null } => Texts.Current["sheet.publisher.unknown"],
        { IsPublisherSure: false } => Texts.Current.Format("sheet.publisher.unsure", ("publisher", PlainName.Of(card.Publisher))),
        _ => PlainName.Of(card.Publisher),
    };

    public void Refresh(IReadOnlyList<ProgramUsage> programs)
    {
        _programs = programs;
        Program = programs.FirstOrDefault(program => string.Equals(program.Id, _programId, StringComparison.OrdinalIgnoreCase));
        OnPropertyChanged(nameof(Facts));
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
