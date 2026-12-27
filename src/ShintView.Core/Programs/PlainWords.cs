using System.Globalization;
using System.Text;

namespace ShintView.Core.Programs;

public static class PlainWords
{
    // "Désactive F-Secure !" becomes "desactive f secure": hidden characters, accents and signs change nothing.
    public static string Of(string text) => string.Join(' ', Split(text));

    public static string[] Split(string text) =>
        new string([.. text.Normalize(NormalizationForm.FormD)
            .Where(letter => CharUnicodeInfo.GetUnicodeCategory(letter) is not (UnicodeCategory.NonSpacingMark or UnicodeCategory.Format))
            .Select(letter => char.IsLetterOrDigit(letter) ? char.ToLowerInvariant(letter) : ' ')])
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);

    public static bool Contains(string words, string name) => $" {words} ".Contains($" {name} ", StringComparison.Ordinal);
}
