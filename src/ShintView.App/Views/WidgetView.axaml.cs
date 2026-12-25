using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using ShintView.App.Theme;
using ShintView.App.ViewModels;
using ShintView.Core.Widgets;

namespace ShintView.App.Views;

public sealed partial class WidgetView : UserControl
{
    private const double FaintOpacity = 0.24;

    private WidgetViewModel? _widget;

    public WidgetView() => InitializeComponent();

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
        if (_widget?.Style is not { } style)
        {
            return;
        }

        Resources.Clear();
        var isCustom = style.Background is not null || style.Text is not null || style.Opacity < 1;
        if (isCustom)
        {
            var background = Color.Parse(WidgetColors.BackgroundOf(style, ActualThemeVariant));
            var text = Color.Parse(WidgetColors.TextOf(style, ActualThemeVariant));
            Resources["Card"] = new SolidColorBrush(background, style.Opacity);
            Resources["Ink"] = new SolidColorBrush(text);
            Resources["InkSoft"] = new SolidColorBrush(text);
            Resources["Line"] = new SolidColorBrush(text, FaintOpacity);
            Resources["FieldLine"] = new SolidColorBrush(text, 0.6);
        }

        Scaler.LayoutTransform = new ScaleTransform(style.Scale, style.Scale);
        Frame.CornerRadius = new CornerRadius(style.Rounding);
        if (style.Font == WidgetStyle.DefaultFont)
        {
            Frame.ClearValue(FontFamilyProperty);
        }
        else
        {
            Frame.SetValue(FontFamilyProperty, new FontFamily(style.Font));
        }
    }
}
