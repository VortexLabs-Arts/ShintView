using System.Globalization;
using System.Text;

namespace ShintView.Core.Widgets;

public static class PieceText
{
    private const int MostMarks = 2;
    private const int EmojiLink = 0x200D;

    public static string Clean(string text, int longest)
    {
        var clean = new StringBuilder();
        var marks = 0;
        foreach (var letter in text.EnumerateRunes())
        {
            marks = Rune.GetUnicodeCategory(letter) is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark ? marks + 1 : 0;
            if (clean.Length + letter.Utf16SequenceLength > longest)
            {
                break;
            }

            if (marks <= MostMarks && IsVisible(letter))
            {
                clean.Append(letter);
            }
        }

        return clean.ToString();
    }

    private static bool IsVisible(Rune letter) => letter.Value == EmojiLink || (letter != Rune.ReplacementChar && Rune.GetUnicodeCategory(letter)
        is not (UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.PrivateUse or UnicodeCategory.OtherNotAssigned
            or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator or UnicodeCategory.Surrogate));
}
