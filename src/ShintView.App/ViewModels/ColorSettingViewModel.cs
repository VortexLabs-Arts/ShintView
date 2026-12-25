using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using ShintView.App.Theme;
using ShintView.Core.Widgets;

namespace ShintView.App.ViewModels;

public sealed record ColorChoice(string? Color, LiveText Name)
{
    public override string ToString() => Name.Value;
}

public sealed partial class ColorSettingViewModel(IReadOnlyList<ColorChoice> choices, Action changed) : ObservableObject
{
    private string? _color;
    private string? _code;

    public IReadOnlyList<ColorChoice> Choices { get; } = choices;

    public string? Color
    {
        get => _color;
        set
        {
            if (value is { } chosen)
            {
                Shade = Avalonia.Media.Color.Parse(chosen).ToHsv();
            }

            Keep(value);
        }
    }

    public ColorChoice? Selected
    {
        get => Choices.FirstOrDefault(choice => string.Equals(choice.Color, _color, StringComparison.OrdinalIgnoreCase));
        set
        {
            if (value is not null)
            {
                Color = value.Color;
            }
        }
    }

    public bool IsFree => Selected is null;

    public string Code
    {
        get => _code ?? _color ?? "";
        set
        {
            var code = value.Trim();
            code = code.StartsWith('#') ? code : $"#{code}";
            if (WidgetStyle.IsColorCode(code))
            {
                Color = code.ToUpperInvariant();
            }
            else
            {
                _code = value;
                OnPropertyChanged(nameof(IsCodeWrong));
            }
        }
    }

    public bool IsCodeWrong => _code is { Length: > 0 };

    [ObservableProperty]
    public partial HsvColor Shade { get; private set; } = new(1, 210, 0.4, 0.5);

    public double Hue
    {
        get => Shade.H;
        set => Pick(value, Shade.S, Shade.V);
    }

    public void Pick(double hue, double saturation, double brightness)
    {
        var shade = new HsvColor(1, Math.Clamp(hue, 0, 359), Math.Clamp(saturation, 0, 1), Math.Clamp(brightness, 0, 1));
        if (shade != Shade)
        {
            Shade = shade;
            var color = shade.ToRgb();
            Keep($"#{color.R:X2}{color.G:X2}{color.B:X2}");
        }
    }

    partial void OnShadeChanged(HsvColor value) => OnPropertyChanged(nameof(Hue));

    private void Keep(string? color)
    {
        _code = null;
        if (color != _color)
        {
            _color = color;
            changed();
        }

        OnPropertyChanged(nameof(Color));
        OnPropertyChanged(nameof(Selected));
        OnPropertyChanged(nameof(IsFree));
        OnPropertyChanged(nameof(Code));
        OnPropertyChanged(nameof(IsCodeWrong));
    }
}
