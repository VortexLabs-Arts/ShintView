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

    public decimal? Width
    {
        get => (decimal)Design.Width;
        set => Resize(value, number => Design.Resize(number, Design.Height));
    }

    public decimal? Height
    {
        get => (decimal)Design.Height;
        set => Resize(value, number => Design.Resize(Design.Width, number));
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

    private WidgetDesign Design => _workshop.Design;

    public void Refresh()
    {
        _isLoading = true;
        Background.Color = Style.Background;
        OnPropertyChanged(new PropertyChangedEventArgs(null));
        _isLoading = false;
    }

    private void Resize(decimal? value, Func<double, WidgetDesign> change)
    {
        if (value is { } number)
        {
            Change(Style with { Design = change((double)number) }, "resize");
        }
    }

    private void Change(WidgetStyle style, string change)
    {
        if (!_isLoading)
        {
            _workshop.Change(style, change);
        }
    }
}
