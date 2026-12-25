using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.Core.Alerts;
using ShintView.Core.Languages;
using ShintView.Core.Services;
using ShintView.Core.Settings;

namespace ShintView.App.ViewModels;

public sealed partial class SettingsViewModel : PageViewModel
{
    private static readonly string ProductVersion = typeof(SettingsViewModel).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];

    private readonly ISoundPlayer _sounds;

    public SettingsViewModel(Preferences preferences, ISoundPlayer sounds)
    {
        Preferences = preferences;
        _sounds = sounds;
        Thresholds = new ThresholdsViewModel(preferences);
        SoundChoices = DescribeSounds();
        preferences.PropertyChanged += (_, _) => OnPropertyChanged(new System.ComponentModel.PropertyChangedEventArgs(null));
        State = PageState.Ready;
    }

    public Preferences Preferences { get; }

    public ThresholdsViewModel Thresholds { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGeneral), nameof(IsAlerts), nameof(IsAbout))]
    public partial int SectionIndex { get; set; }

    [ObservableProperty]
    public partial bool WasRepaired { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<Choice<AlertSound>> SoundChoices { get; private set; }

    public bool IsGeneral => SectionIndex == 0;

    public bool IsAlerts => SectionIndex == 1;

    public bool IsAbout => SectionIndex == 2;

    public int LanguageIndex
    {
        get => Text.Language == Localizer.French ? 1 : 0;
        set => Text.Use(value == 1 ? Localizer.French : Localizer.English);
    }

    public int AppearanceIndex
    {
        get => (int)Preferences.Appearance;
        set => Preferences.Appearance = (Appearance)Math.Max(0, value);
    }

    public int QuietIndex
    {
        get => (int)Preferences.Quiet;
        set => Preferences.Quiet = (Quiet)Math.Max(0, value);
    }

    public Choice<AlertSound>? WatchSound
    {
        get => ChoiceOf(Preferences.WatchSound);
        set => Preferences.WatchSound = value?.Value ?? Preferences.WatchSound;
    }

    public Choice<AlertSound>? HighSound
    {
        get => ChoiceOf(Preferences.HighSound);
        set => Preferences.HighSound = value?.Value ?? Preferences.HighSound;
    }

    public Choice<AlertSound>? CriticalSound
    {
        get => ChoiceOf(Preferences.CriticalSound);
        set => Preferences.CriticalSound = value?.Value ?? Preferences.CriticalSound;
    }

    public string VersionText => Text.Format("about.version", ("version", ProductVersion));

    public string VolumeText => Format.Percent(Preferences.Volume);

    protected override void OnLanguageChanged()
    {
        SoundChoices = DescribeSounds();
        base.OnLanguageChanged();
    }

    private static string SoundKey(AlertSound sound) => sound switch
    {
        AlertSound.None => "sound.none",
        AlertSound.SmallBell => "sound.smallbell",
        AlertSound.Chime => "sound.chime",
        AlertSound.LowTwice => "sound.lowtwice",
        AlertSound.Drop => "sound.drop",
        AlertSound.Wood => "sound.wood",
        AlertSound.Rising => "sound.rising",
        AlertSound.Glass => "sound.glass",
        _ => "sound.pulse",
    };

    private static Choice<AlertSound>[] DescribeSounds() =>
        [.. Enum.GetValues<AlertSound>().Select(sound => new Choice<AlertSound>(sound, Text[SoundKey(sound)]))];

    private Choice<AlertSound>? ChoiceOf(AlertSound sound) => SoundChoices.FirstOrDefault(choice => choice.Value == sound);

    [RelayCommand]
    private void Play(Choice<AlertSound>? choice)
    {
        if (choice is not null and not { Value: AlertSound.None })
        {
            _sounds.Play(choice.Value, Preferences.Volume);
        }
    }

    [RelayCommand]
    private void DismissRepair() => WasRepaired = false;
}
