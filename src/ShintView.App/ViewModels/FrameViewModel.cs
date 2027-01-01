using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using ShintView.App.Theme;
using ShintView.Core.Widgets;

namespace ShintView.App.ViewModels;

public sealed class FrameViewModel : ObservableObject
{
    private readonly WorkshopViewModel _workshop;
    private bool _isLoading;

    public FrameViewModel(WorkshopViewModel workshop)
    {
        _workshop = workshop;
        Background = new ColorSettingViewModel(
            WidgetEditorViewModel.Backgrounds, () => Change(Style with { Background = Background!.Color }, nameof(Background)));
    }

    public ColorSettingViewModel Background { get; }

    public bool HasNoBackground
    {
        get => Style.HasNoBackground;
        set => Change(Style with { HasNoBackground = value }, nameof(HasNoBackground));
    }

    public double Rounding
    {
        get => Style.Rounding;
        set => Change(Style with { Rounding = value }, nameof(Rounding));
    }

    public double Transparency
    {
        get => Math.Round((1 - Style.Opacity) * 100);
        set => Change(Style with { Opacity = 1 - (value / 100) }, nameof(Transparency));
    }

    public string RoundingText => $"{Rounding:0}";

    public string TransparencyText => Texts.Format.Percent(Transparency);

    private WidgetStyle Style => _workshop.Style;

    public void Refresh()
    {
        _isLoading = true;
        Background.Color = Style.Background;
        OnPropertyChanged(new PropertyChangedEventArgs(null));
        _isLoading = false;
    }

    private void Change(WidgetStyle style, string change)
    {
        if (!_isLoading)
        {
            _workshop.Change(style, change);
        }
    }
}
