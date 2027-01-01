using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.App.Theme;
using ShintView.Core.Alerts;
using ShintView.Core.Measures;
using ShintView.Core.Settings;
using ShintView.Core.Widgets;

namespace ShintView.App.ViewModels;

public sealed partial class WidgetValueRow(Measure measure, bool isShown, Action changed) : ObservableObject
{
    public Measure Measure { get; } = measure;

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    public partial bool IsShown { get; set; } = isShown;

    partial void OnIsShownChanged(bool value) => changed();
}

public sealed partial class WidgetEditorViewModel : PageViewModel
{
    private readonly Preferences _preferences;
    private readonly Action<WidgetStyle?> _openWorkshop;
    private bool _isLoading;
    private WidgetPlace _place = WidgetPlace.Default;

    public WidgetEditorViewModel(Preferences preferences, Action<WidgetStyle?> openWorkshop)
    {
        _openWorkshop = openWorkshop;
        _preferences = preferences;
        Thresholds = new ThresholdsViewModel(preferences);
        Preview = new WidgetViewModel(preferences.Widget, preferences.Thresholds);
        Background = new ColorSettingViewModel(Backgrounds, Update);
        TextColor = new ColorSettingViewModel(TextColors, Update);
        Bars = new ColorSettingViewModel(TextColors, Update);
        PatternColor = new ColorSettingViewModel(TextColors, Update);
        preferences.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Preferences.Widget))
            {
                Load(preferences.Widget, preferences.WidgetPlace);
            }
            else if (e.PropertyName == nameof(Preferences.WidgetPlace))
            {
                Follow(preferences.WidgetPlace);
            }
            else if (e.PropertyName is nameof(Preferences.ShowsWidget) or nameof(Preferences.WidgetHiddenUntil))
            {
                OnPropertyChanged(nameof(IsShown));
                OnPropertyChanged(nameof(HiddenText));
            }
            else if (e.PropertyName == nameof(Preferences.SavedStyles))
            {
                OnPropertyChanged(nameof(SavedStyles));
            }
            else if (e.PropertyName == nameof(Preferences.Thresholds))
            {
                Preview.Thresholds = preferences.Thresholds;
            }
        };
        Load(preferences.Widget, preferences.WidgetPlace);
        ShowExample();
        State = PageState.Ready;
    }

    public static IReadOnlyList<ColorChoice> Backgrounds { get; } =
    [
        new(null, new LiveText("color.auto")),
        new(WidgetColors.Named("Widget.Black"), new LiveText("color.black")),
        new(WidgetColors.Named("Widget.Coal"), new LiveText("color.gray")),
        new(WidgetColors.Named("Widget.Navy"), new LiveText("color.navy")),
        new(WidgetColors.Named("Widget.Pine"), new LiveText("color.pine")),
        new(WidgetColors.Named("Widget.White"), new LiveText("color.white")),
        new(WidgetColors.Named("Widget.Sand"), new LiveText("color.sand")),
    ];

    public static IReadOnlyList<ColorChoice> TextColors { get; } =
    [
        new(null, new LiveText("color.auto")),
        new(WidgetColors.Named("Widget.White"), new LiveText("color.white")),
        new(WidgetColors.Named("Widget.LightGray"), new LiveText("color.lightgray")),
        new(WidgetColors.Named("Widget.Gray"), new LiveText("color.gray")),
        new(WidgetColors.Named("Widget.Black"), new LiveText("color.black")),
        new(WidgetColors.Named("Widget.Navy"), new LiveText("color.navy")),
        new(WidgetColors.Named("Widget.Sand"), new LiveText("color.sand")),
    ];

    public ThresholdsViewModel Thresholds { get; }

    public WidgetViewModel Preview { get; }

    [ObservableProperty]
    public partial IReadOnlyList<WidgetValueRow> Values { get; private set; } = [];

    public ColorSettingViewModel Background { get; }

    public ColorSettingViewModel TextColor { get; }

    public ColorSettingViewModel Bars { get; }

    public ColorSettingViewModel PatternColor { get; }

    public Action PlaceWithMouse { get; set; } = () => { };

    public bool IsShown => _preferences.ShowsWidget;

    public string HiddenText => _preferences.HiddenWidgetText;

    public IReadOnlyList<SavedStyle> SavedStyles => _preferences.SavedStyles;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(KeepStyleCommand))]
    public partial string StyleName { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCreated), nameof(IsReadyMade), nameof(HasFrame), nameof(HasBackground), nameof(HasBars), nameof(HasDisplay), nameof(HasPattern))]
    public partial WidgetDesign? Design { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFrame), nameof(HasBackground), nameof(HasBars), nameof(HasDisplay), nameof(HasPattern))]
    public partial int ModelIndex { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBackground), nameof(HasPattern))]
    public partial bool HasNoBackground { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBars))]
    public partial int DisplayIndex { get; set; }

    [ObservableProperty]
    public partial int DirectionIndex { get; set; }

    [ObservableProperty]
    public partial bool ColorsOnlyAlerts { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPattern))]
    public partial int PatternIndex { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PatternStrengthText))]
    public partial double PatternStrength { get; set; }

    [ObservableProperty]
    public partial bool StaysOnTop { get; set; }

    [ObservableProperty]
    public partial bool PassesClicks { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ScaleText))]
    public partial double ScalePercent { get; set; }

    [ObservableProperty]
    public partial int CornerIndex { get; set; }

    [ObservableProperty]
    public partial bool IsFree { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TransparencyText))]
    public partial double Transparency { get; set; }

    [ObservableProperty]
    public partial string Font { get; set; } = WidgetStyle.DefaultFont;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RoundingText))]
    public partial double Rounding { get; set; }

    [ObservableProperty]
    public partial int ExampleIndex { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(CancelCommand))]
    public partial bool HasChanges { get; private set; }

    [ObservableProperty]
    public partial bool IsHardToRead { get; private set; }

    [ObservableProperty]
    public partial WidgetStyle Draft { get; private set; } = WidgetStyle.Default;

    [ObservableProperty]
    public partial WidgetPlace DraftPlace { get; private set; } = WidgetPlace.Default;

    public bool IsCreated => Design is not null;

    public bool IsReadyMade => !IsCreated;

    public bool HasFrame => IsCreated || ModelIndex != (int)WidgetModel.Numbers;

    public bool HasBackground => HasFrame && !HasNoBackground;

    public bool HasDisplay => IsReadyMade && HasFrame;

    public bool HasBars => HasDisplay && DisplayIndex != (int)WidgetDisplay.Number;

    public bool HasPattern => HasBackground && PatternIndex != (int)WidgetPattern.Plain;

    public string PatternStrengthText => Format.Percent(PatternStrength);

    public string ScaleText => Format.Percent(ScalePercent);

    public string TransparencyText => Format.Percent(Transparency);

    public string RoundingText => $"{Rounding:0}";

    protected override void OnLanguageChanged()
    {
        NameValues();
        base.OnLanguageChanged();
    }

    partial void OnHasNoBackgroundChanged(bool value) => Update();

    partial void OnModelIndexChanged(int value) => Update();

    partial void OnScalePercentChanged(double value) => Update();

    partial void OnCornerIndexChanged(int value)
    {
        IsFree &= value < 0;
        Update();
    }

    partial void OnTransparencyChanged(double value) => Update();

    partial void OnDisplayIndexChanged(int value) => Update();

    partial void OnDirectionIndexChanged(int value) => Update();

    partial void OnColorsOnlyAlertsChanged(bool value) => Update();

    partial void OnPatternIndexChanged(int value) => Update();

    partial void OnPatternStrengthChanged(double value) => Update();

    partial void OnPassesClicksChanged(bool value) => Update();

    partial void OnStaysOnTopChanged(bool value)
    {
        if (!_isLoading)
        {
            PassesClicks = value;
            Update();
        }
    }

    partial void OnFontChanged(string value) => Update();

    partial void OnRoundingChanged(double value) => Update();

    partial void OnExampleIndexChanged(int value) => ShowExample();

    public void Move(WidgetValueRow row, int position)
    {
        var rows = Values.ToList();
        rows.Remove(row);
        rows.Insert(Math.Clamp(position, 0, rows.Count), row);
        Values = rows;
        Update();
    }

    private void Load(WidgetStyle style, WidgetPlace place)
    {
        _isLoading = true;
        _place = place;
        ShowCorner(place.Corner);
        Design = style.Design;
        ModelIndex = (int)(style.Model == WidgetModel.Created ? WidgetModel.Normal : style.Model);
        Values = [.. style.Values.Select(value => new WidgetValueRow(value.Measure, value.IsShown, Update))];
        NameValues();
        ScalePercent = Math.Round(style.Scale * 100);
        Transparency = Math.Round((1 - style.Opacity) * 100);
        HasNoBackground = style.HasNoBackground;
        Background.Color = style.Background;
        TextColor.Color = style.Text;
        Bars.Color = style.Bars;
        PatternColor.Color = style.PatternColor;
        PatternIndex = (int)style.Pattern;
        PatternStrength = Math.Round(style.PatternStrength * 100);
        DisplayIndex = (int)style.Display;
        DirectionIndex = style.IsColumn ? 1 : 0;
        ColorsOnlyAlerts = style.ColorsOnlyAlerts;
        StaysOnTop = place.StaysOnTop;
        PassesClicks = place.PassesClicks;
        Font = style.Font;
        Rounding = style.Rounding;
        _isLoading = false;
        Update();
    }

    private void Follow(WidgetPlace place)
    {
        _isLoading = true;
        if (place.Corner != _place.Corner)
        {
            ShowCorner(place.Corner);
        }

        StaysOnTop = place.StaysOnTop == _place.StaysOnTop ? StaysOnTop : place.StaysOnTop;
        PassesClicks = place.PassesClicks == _place.PassesClicks ? PassesClicks : place.PassesClicks;
        _place = place;
        _isLoading = false;
        Update();
    }

    private void ShowCorner(WidgetCorner corner)
    {
        IsFree = corner == WidgetCorner.Free;
        CornerIndex = IsFree ? -1 : (int)corner;
    }

    private void NameValues()
    {
        foreach (var value in Values)
        {
            value.Name = Text[$"{MeasureViewModel.NameKey(value.Measure)}.any"];
        }
    }

    private void Update()
    {
        if (_isLoading)
        {
            return;
        }

        Draft = new WidgetStyle
        {
            Model = IsCreated ? WidgetModel.Created : (WidgetModel)Math.Max(0, ModelIndex),
            Design = Design,
            Values = [.. Values.Select(value => new WidgetValue(value.Measure, value.IsShown))],
            Scale = ScalePercent / 100,
            Opacity = 1 - (Transparency / 100),
            HasNoBackground = HasNoBackground,
            Background = Background.Color,
            Text = TextColor.Color,
            Bars = Bars.Color,
            PatternColor = PatternColor.Color,
            Pattern = (WidgetPattern)Math.Max(0, PatternIndex),
            PatternStrength = PatternStrength / 100,
            Display = (WidgetDisplay)Math.Max(0, DisplayIndex),
            IsColumn = DirectionIndex == 1,
            ColorsOnlyAlerts = ColorsOnlyAlerts,
            Font = Font,
            Rounding = Rounding,
        };
        DraftPlace = _preferences.WidgetPlace with
        {
            Corner = IsFree ? WidgetCorner.Free : (WidgetCorner)Math.Max(0, CornerIndex),
            StaysOnTop = StaysOnTop,
            PassesClicks = PassesClicks,
        };
        Preview.Style = Draft;
        IsHardToRead = !WidgetColors.AreReadable(Draft);
        HasChanges = !Draft.LooksLike(_preferences.Widget) || DraftPlace != _preferences.WidgetPlace;
    }

    private void ShowExample() => (ExampleIndex == 0 ? WidgetExample.Calm : WidgetExample.High).ShowIn(Preview);

    [RelayCommand]
    private void HideForAnHour() => _preferences.HideWidget(isForAnHour: true);

    [RelayCommand]
    private void Hide() => _preferences.HideWidget(isForAnHour: false);

    [RelayCommand]
    private void ShowAgain() => _preferences.ShowsWidget = true;

    [RelayCommand]
    private void Place()
    {
        ShowCorner(_preferences.WidgetPlace.Corner);
        PlaceWithMouse();
    }

    [RelayCommand]
    private void Create() => _openWorkshop(null);

    [RelayCommand]
    private void Modify() => _openWorkshop(Draft);

    [RelayCommand]
    private void UseReadyMade() => Load(Draft with { Model = WidgetModel.Normal, Design = null }, DraftPlace);

    [RelayCommand]
    private void MoveUp(WidgetValueRow row) => Move(row, IndexOf(row) - 1);

    [RelayCommand]
    private void MoveDown(WidgetValueRow row) => Move(row, IndexOf(row) + 1);

    [RelayCommand(CanExecute = nameof(HasChanges))]
    private void Save()
    {
        var place = DraftPlace;
        _preferences.Widget = Draft;
        _preferences.WidgetPlace = place;
        Update();
    }

    [RelayCommand(CanExecute = nameof(HasChanges))]
    private void Cancel() => Load(_preferences.Widget, _preferences.WidgetPlace);

    [RelayCommand]
    private void Reset() => Load(WidgetStyle.Default, WidgetPlace.Default);

    [RelayCommand]
    private void FixColors()
    {
        Background.Color = null;
        TextColor.Color = null;
        PatternColor.Color = null;
        PatternIndex = (int)WidgetPattern.Plain;
        Transparency = 0;
    }

    [RelayCommand(CanExecute = nameof(HasStyleName))]
    private void KeepStyle()
    {
        var style = new SavedStyle(StyleName.Trim(), Draft);
        _preferences.SavedStyles = [.. SavedStyles.Where(other => other.Name != style.Name), style];
        StyleName = "";
    }

    [RelayCommand]
    private void UseStyle(SavedStyle style) => Load(style.Style, DraftPlace);

    [RelayCommand]
    private void DeleteStyle(SavedStyle style) =>
        _preferences.SavedStyles = [.. SavedStyles.Where(other => other != style)];

    private bool HasStyleName() => !string.IsNullOrWhiteSpace(StyleName);

    private int IndexOf(WidgetValueRow row) => Values.ToList().IndexOf(row);
}
