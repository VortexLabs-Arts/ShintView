using System.Globalization;
using System.Text;

namespace ShintView.Core.Programs;

public static class PlainName
{
    private const int Longest = 80;
    private const string Nothing = "?";

    // A name chosen by someone else must stay one readable line: no line break, no hidden or reversing character.
    public static string Of(string name, int longest = Longest)
    {
        if (name.Length <= longest && name.Length > 0 && name.All(letter => char.IsAsciiLetterOrDigit(letter) || letter is '.' or '-' or '_'))
        {
            return name;
        }

        var line = string.Concat(name.EnumerateRunes().Where(IsShown).Select(letter => letter.ToString())).Trim();
        if (line.Length > longest)
        {
            var end = char.IsHighSurrogate(line[longest - 1]) ? longest - 1 : longest;
            line = $"{line[..end]}…";
        }

        return line.Length > 0 ? line : Nothing;
    }

    private static bool IsShown(Rune letter) => Rune.GetUnicodeCategory(letter) is not (UnicodeCategory.Control or UnicodeCategory.Format
        or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator);
}
