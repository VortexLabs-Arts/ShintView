using System.ComponentModel;
using System.Globalization;
using System.Text.Json;

namespace ShintView.Core.Languages;

public sealed class Localizer : INotifyPropertyChanged
{
    public const string English = "en";
    public const string French = "fr";

    private static readonly PropertyChangedEventArgs EverythingChanged = new(null);

    private Dictionary<string, string> _texts;

    public Localizer(string language = English)
    {
        Language = Supported(language);
        _texts = Load(Language);
        Culture = CultureOf(Language);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Language { get; private set; }

    public CultureInfo Culture { get; private set; }

    public string this[string key] => _texts.TryGetValue(key, out var text) ? text : key;

    public string Format(string key, params (string Name, string Value)[] values)
    {
        var text = this[key];
        foreach (var (name, value) in values)
        {
            text = text.Replace("{" + name + "}", value, StringComparison.Ordinal);
        }

        return text;
    }

    public void Use(string language)
    {
        var supported = Supported(language);
        if (supported == Language)
        {
            return;
        }

        Language = supported;
        _texts = Load(supported);
        Culture = CultureOf(supported);
        PropertyChanged?.Invoke(this, EverythingChanged);
    }

    public static Dictionary<string, string> Load(string language)
    {
        using var stream = typeof(Localizer).Assembly.GetManifestResourceStream($"{language}.json")
            ?? throw new InvalidOperationException($"Language file not found: {language}");
        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream)
            ?? throw new InvalidOperationException($"Language file is empty: {language}");
    }

    private static string Supported(string language) => language == French ? French : English;

    private static CultureInfo CultureOf(string language) =>
        CultureInfo.GetCultureInfo(language == French ? "fr-FR" : "en-US");
}
