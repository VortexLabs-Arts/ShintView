using Avalonia.Data;
using Avalonia.Markup.Xaml;
using CommunityToolkit.Mvvm.ComponentModel;
using ShintView.Core.Languages;

namespace ShintView.App.Theme;

public static class Texts
{
    public static Localizer Current { get; } = new();

    public static Formatter Format { get; } = new(Current);
}

public sealed class LiveText : ObservableObject
{
    private readonly string _key;

    public LiveText(string key)
    {
        _key = key;
        Texts.Current.PropertyChanged += (_, _) => OnPropertyChanged(nameof(Value));
    }

    public string Value => Texts.Current[_key];

    public override string ToString() => Value;
}

public sealed class TrExtension(string key) : MarkupExtension
{
    public string Key { get; } = key;

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new ReflectionBinding($"[{Key}]") { Source = Texts.Current, Mode = BindingMode.OneWay };
}
