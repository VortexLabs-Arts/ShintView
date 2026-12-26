using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.App.Theme;
using ShintView.Core.Alerts;
using ShintView.Core.Languages;
using ShintView.Core.Measures;
using ShintView.Core.Widgets;

namespace ShintView.App.ViewModels;

public sealed record WidgetModelChoice(WidgetModel Model, LiveText Name, WidgetViewModel Preview)
{
    public override string ToString() => Name.Value;
}

public sealed partial class WelcomeViewModel : PageViewModel
{
    private const long Gigabyte = 1L << 30;
    private const int LastStep = 2;

    private static readonly SystemSnapshot Example = new(
        default, 12, 7 * Gigabyte, 16 * Gigabyte, 5, "C:", 210 * Gigabyte, 476 * Gigabyte);

    private readonly Preferences _preferences;
    private readonly Action _finished;

    public WelcomeViewModel(Preferences preferences, Action finished)
    {
        _preferences = preferences;
        _finished = finished;
        Models =
        [
            Choice(WidgetModel.Mini, "widget.model.mini"),
            Choice(WidgetModel.Normal, "widget.model.normal"),
            Choice(WidgetModel.Complete, "widget.model.complete"),
            Choice(WidgetModel.Numbers, "widget.model.numbers"),
        ];
        SelectedModel = Models[1];
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(
        nameof(IsLanguageStep), nameof(IsWidgetStep), nameof(IsUpdateStep), nameof(StepText), nameof(NextText), nameof(CanGoBack))]
    public partial int Step { get; set; }

    public bool IsLanguageStep => Step == 0;

    public bool IsWidgetStep => Step == 1;

    public bool IsUpdateStep => Step == LastStep;

    public bool CanGoBack => Step > 0;

    public string StepText => Text.Format("welcome.step", ("current", $"{Step + 1}"), ("total", $"{LastStep + 1}"));

    public string NextText => Text[Step == LastStep ? "welcome.finish" : "welcome.next"];

    public bool IsEnglish
    {
        get => Text.Language == Localizer.English;
        set => UseLanguage(value, Localizer.English);
    }

    public bool IsFrench
    {
        get => Text.Language == Localizer.French;
        set => UseLanguage(value, Localizer.French);
    }

    public IReadOnlyList<WidgetModelChoice> Models { get; }

    [ObservableProperty]
    public partial WidgetModelChoice SelectedModel { get; set; }

    [ObservableProperty]
    public partial bool StartsWithWindows { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StaysOffline))]
    public partial bool LooksForUpdates { get; set; } = true;

    public bool StaysOffline
    {
        get => !LooksForUpdates;
        set => LooksForUpdates = !value;
    }

    private static WidgetModelChoice Choice(WidgetModel model, string nameKey)
    {
        var preview = new WidgetViewModel(WidgetStyle.Default with { Model = model }, MeasureThresholds.Defaults);
        preview.Show(Example, Verdict.Fine, null, []);
        return new WidgetModelChoice(model, new LiveText(nameKey), preview);
    }

    private static void UseLanguage(bool isChosen, string language)
    {
        if (isChosen)
        {
            Text.Use(language);
        }
    }

    [RelayCommand]
    private void Next()
    {
        if (Step < LastStep)
        {
            KeepStep();
            Step++;
            return;
        }

        KeepStep();
        Finish();
    }

    [RelayCommand]
    private void Back() => Step--;

    [RelayCommand]
    private void Skip()
    {
        if (Step < LastStep)
        {
            Step++;
            return;
        }

        Finish();
    }

    private void Finish()
    {
        _preferences.HasFinishedWelcome = true;
        _finished();
    }

    private void KeepStep()
    {
        if (IsWidgetStep)
        {
            _preferences.Widget = _preferences.Widget with { Model = SelectedModel.Model };
            _preferences.StartsWithWindows = StartsWithWindows;
        }
        else if (IsUpdateStep)
        {
            _preferences.LooksForUpdates = LooksForUpdates;
        }
    }
}
