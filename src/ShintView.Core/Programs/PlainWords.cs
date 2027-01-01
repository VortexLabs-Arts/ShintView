using System.Globalization;
using System.Text;

namespace ShintView.Core.Programs;

public static class PlainWords
{
    // "Désactive F-Secure !" becomes "desactive f secure": hidden characters, accents and signs change nothing.
    public static string Of(string text) => string.Join(' ', Split(text));

    public static string[] Split(string text) =>
        new string([.. PlainName.Of(text, int.MaxValue).Normalize(NormalizationForm.FormD)
            .Where(letter => CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark)
            .Select(letter => char.IsLetterOrDigit(letter) ? char.ToLowerInvariant(letter) : ' ')])
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);

    public static bool Contains(string words, string name) => $" {words} ".Contains($" {name} ", StringComparison.Ordinal);
}
