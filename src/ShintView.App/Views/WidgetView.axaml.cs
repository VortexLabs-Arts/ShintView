using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using ShintView.App.Controls;
using ShintView.App.Theme;
using ShintView.App.ViewModels;
using ShintView.Core.Widgets;

namespace ShintView.App.Views;

public sealed partial class WidgetView : UserControl
{
    private const double FaintOpacity = 0.24;

    public static readonly StyledProperty<bool> IsBareProperty = AvaloniaProperty.Register<WidgetView, bool>(nameof(IsBare));

    private WidgetViewModel? _widget;

    public WidgetView()
    {
        InitializeComponent();
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.Antialias);
    }

    public bool IsBare
    {
        get => GetValue(IsBareProperty);
        set => SetValue(IsBareProperty, value);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        _widget?.PropertyChanged -= OnWidgetChanged;
        _widget = DataContext as WidgetViewModel;
        _widget?.PropertyChanged += OnWidgetChanged;
        Apply();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ThemeVariantScope.ActualThemeVariantProperty)
        {
            Apply();
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Apply();
    }

    private void OnWidgetChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WidgetViewModel.Style))
        {
            Apply();
        }
    }

    private void Apply()
    {
        if (_widget?.Style is not { } style || !this.IsAttachedToVisualTree() || !WidgetColors.Themes.Contains(ActualThemeVariant))
        {
            return;
        }

        Resources.Clear();
        Scope.RequestedThemeVariant = WidgetColors.ThemeOf(style, ActualThemeVariant);
        Halo.SetIsShown(Frame, style.HasNoBackground && style.Model != WidgetModel.Numbers);
        if (style.Model == WidgetModel.Numbers)
        {
            ApplyNumbers(style);
        }
        else
        {
            ApplyFrame(style);
        }

        Scaler.LayoutTransform = new ScaleTransform(style.Scale, style.Scale);
        if (style.Font == WidgetStyle.DefaultFont)
        {
            Frame.ClearValue(FontFamilyProperty);
        }
        else
        {
            Frame.SetValue(FontFamilyProperty, new FontFamily(style.Font));
        }
    }

    private void ApplyNumbers(WidgetStyle style)
    {
        var letters = WidgetColors.NumbersOf(style);
        Resources["Numbers.Ink"] = new SolidColorBrush(Color.Parse(letters));
        Resources["Numbers.Outline"] = new SolidColorBrush(Color.Parse(WidgetColors.OutlineOf(letters)));
        RemoveBackground();
    }

    private void RemoveBackground()
    {
        Frame.Background = Brushes.Transparent;
        Frame.BorderThickness = default;
        Pattern.Pattern = WidgetPattern.Plain;
    }

    private void ApplyFrame(WidgetStyle style)
    {
        if (style.HasNoBackground)
        {
            RemoveBackground();
            UseColors(style);
            return;
        }

        Frame.ClearValue(Border.BackgroundProperty);
        if (IsBare)
        {
            Frame.BorderThickness = default;
        }
        else
        {
            Frame.ClearValue(Border.BorderThicknessProperty);
        }

        Frame.CornerRadius = new CornerRadius(style.Rounding);
        Texture.CornerRadius = new CornerRadius(Math.Max(0, style.Rounding - 1));
        Pattern.Pattern = style.Pattern;
        Pattern.Foreground = new SolidColorBrush(
            Color.Parse(WidgetColors.PatternOf(style, ActualThemeVariant)), style.PatternStrength);
        if (!WidgetColors.IsNeutral(style))
        {
            Resources["Card"] = new SolidColorBrush(Color.Parse(WidgetColors.BackgroundOf(style, ActualThemeVariant)), style.Opacity);
            UseColors(style);
        }
        else
        {
            UseBars(style);
        }
    }

    private void UseColors(WidgetStyle style)
    {
        var text = Color.Parse(WidgetColors.TextOf(style, ActualThemeVariant));
        Resources["Ink"] = new SolidColorBrush(text);
        Resources["InkSoft"] = new SolidColorBrush(text);
        Resources["Line"] = new SolidColorBrush(text, FaintOpacity);
        Resources["FieldLine"] = new SolidColorBrush(text, style.HasNoBackground ? 1 : 0.6);
        UseBars(style);
    }

    private void UseBars(WidgetStyle style)
    {
        if (style.Bars is { } bars)
        {
            Resources["FieldLine"] = new SolidColorBrush(Color.Parse(bars));
        }
    }
}
