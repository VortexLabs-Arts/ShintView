using System.Globalization;

namespace ShintView.Core.Design;

public static class Contrast
{
    public const double Minimum = 4.5;

    public static double Ratio(string first, string second) => Ratio(Parse(first), Parse(second));

    public static double WorstRatioThrough(string text, string background, double opacity) => Math.Min(
        RatioOver(text, background, opacity, byte.MinValue),
        RatioOver(text, background, opacity, byte.MaxValue));

    private static double RatioOver(string text, string background, double opacity, byte behind)
    {
        var top = Parse(background);
        var mixed = (Mix(top.Red, behind, opacity), Mix(top.Green, behind, opacity), Mix(top.Blue, behind, opacity));
        return Ratio(Parse(text), mixed);
    }

    private static double Ratio((byte Red, byte Green, byte Blue) first, (byte Red, byte Green, byte Blue) second)
    {
        var a = Luminance(first);
        var b = Luminance(second);
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    private static byte Mix(byte top, byte bottom, double opacity) =>
        (byte)Math.Round((top * opacity) + (bottom * (1 - opacity)));

    private static double Luminance((byte Red, byte Green, byte Blue) color) =>
        (0.2126 * Linear(color.Red)) + (0.7152 * Linear(color.Green)) + (0.0722 * Linear(color.Blue));

    private static double Linear(byte channel)
    {
        var value = channel / 255.0;
        return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }

    private static (byte Red, byte Green, byte Blue) Parse(string color)
    {
        var digits = color.AsSpan(color.Length - 6);
        return (Channel(digits[..2]), Channel(digits[2..4]), Channel(digits[4..6]));
    }

    private static byte Channel(ReadOnlySpan<char> digits) =>
        byte.Parse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
}
