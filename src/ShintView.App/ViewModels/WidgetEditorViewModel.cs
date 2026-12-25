using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.App.Theme;
using ShintView.Core.Alerts;
using ShintView.Core.Measures;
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

public sealed record ColorChoice(string? Color, LiveText Name)
{
    public override string ToString() => Name.Value;
}

public sealed partial class WidgetEditorViewModel : PageViewModel
{
    private static readonly SystemSnapshot CalmExample = Example(memoryShare: 0.44);
    private static readonly SystemSnapshot AlertExample = Example(memoryShare: 0.84);

    private static readonly Verdict AlertVerdict =
        Verdict.Of(new Diagnosis(AlertLevel.High, Measure.Memory, "memory.high.many"));

    private readonly Preferences _preferences;
    private bool _isLoading;

    public WidgetEditorViewModel(Preferences preferences)
    {
        _preferences = preferences;
        Thresholds = new ThresholdsViewModel(preferences);
        Preview = new WidgetViewModel(preferences.Widget, preferences.Thresholds);
        Fonts = [WidgetStyle.DefaultFont, "Segoe UI", "Arial", "Consolas"];
        preferences.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(Preferences.Widget) or nameof(Preferences.WidgetPlace))
            {
                Load(preferences.Widget, preferences.WidgetPlace);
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

    public IReadOnlyList<string> Fonts { get; }

    [ObservableProperty]
    public partial IReadOnlyList<WidgetValueRow> Values { get; private set; } = [];

    [ObservableProperty]
    public partial int ModelIndex { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ScaleText))]
    public partial double ScalePercent { get; set; }

    [ObservableProperty]
    public partial int CornerIndex { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TransparencyText))]
    public partial double Transparency { get; set; }

    [ObservableProperty]
    public partial ColorChoice? Background { get; set; }

    [ObservableProperty]
    public partial ColorChoice? TextColor { get; set; }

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

    public string ScaleText => Format.Percent(ScalePercent);

    public string TransparencyText => Format.Percent(Transparency);

    public string RoundingText => $"{Rounding:0}";

    protected override void OnLanguageChanged()
    {
        NameValues();
        base.OnLanguageChanged();
    }

    partial void OnModelIndexChanged(int value) => Update();

    partial void OnScalePercentChanged(double value) => Update();

    partial void OnCornerIndexChanged(int value) => Update();

    partial void OnTransparencyChanged(double value) => Update();

    partial void OnBackgroundChanged(ColorChoice? value) => Update();

    partial void OnTextColorChanged(ColorChoice? value) => Update();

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

    private static SystemSnapshot Example(double memoryShare)
    {
        const long gigabyte = 1L << 30;
        return new SystemSnapshot(
            default, 23, (long)(16 * gigabyte * memoryShare), 16 * gigabyte, 8, "C:", 210 * gigabyte, 476 * gigabyte);
    }

    private void Load(WidgetStyle style, WidgetPlace place)
    {
        _isLoading = true;
        CornerIndex = (int)place.Corner;
        ModelIndex = (int)style.Model;
        Values = [.. style.Values.Select(value => new WidgetValueRow(value.Measure, value.IsShown, Update))];
        NameValues();
        ScalePercent = Math.Round(style.Scale * 100);
        Transparency = Math.Round((1 - style.Opacity) * 100);
        Background = Backgrounds.FirstOrDefault(choice => choice.Color == style.Background);
        TextColor = TextColors.FirstOrDefault(choice => choice.Color == style.Text);
        Font = style.Font;
        Rounding = style.Rounding;
        _isLoading = false;
        Update();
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
            Model = (WidgetModel)Math.Max(0, ModelIndex),
            Values = [.. Values.Select(value => new WidgetValue(value.Measure, value.IsShown))],
            Scale = ScalePercent / 100,
            Opacity = 1 - (Transparency / 100),
            Background = Background?.Color,
            Text = TextColor?.Color,
            Font = Font,
            Rounding = Rounding,
        };
        DraftPlace = _preferences.WidgetPlace with { Corner = (WidgetCorner)Math.Max(0, CornerIndex) };
        Preview.Style = Draft;
        IsHardToRead = !WidgetColors.AreReadable(Draft);
        HasChanges = !Draft.LooksLike(_preferences.Widget) || DraftPlace != _preferences.WidgetPlace;
    }

    private void ShowExample() => Preview.Show(
        ExampleIndex == 0 ? CalmExample : AlertExample,
        ExampleIndex == 0 ? Verdict.Fine : AlertVerdict,
        null,
        []);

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
        Background = Backgrounds[0];
        TextColor = TextColors[0];
        Transparency = 0;
    }

    private int IndexOf(WidgetValueRow row) => Values.ToList().IndexOf(row);
}
