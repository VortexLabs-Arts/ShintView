using System.Globalization;

namespace ShintView.Core.Design;

public static class Contrast
{
    public const double Minimum = 4.5;

    public static double Ratio(string first, string second) => Ratio(Luminance(Parse(first)), Luminance(Parse(second)));

    public static double WorstRatioThrough(string text, params ReadOnlySpan<(string Color, double Opacity)> layers) =>
        WorstRatioThrough(text, 1, layers);

    public static double WorstRatioThrough(string text, double opacity, params ReadOnlySpan<(string Color, double Opacity)> layers)
    {
        var dark = Cover((byte.MinValue, byte.MinValue, byte.MinValue), layers);
        var light = Cover((byte.MaxValue, byte.MaxValue, byte.MaxValue), layers);
        var letters = Luminance(Parse(text));
        return letters >= Luminance(dark) && letters <= Luminance(light)
            ? 1
            : Math.Min(RatioOver(dark), RatioOver(light));

        double RatioOver((byte Red, byte Green, byte Blue) behind) => Ratio(Luminance(Cover(behind, [(text, opacity)])), Luminance(behind));
    }

    public static double Distance(string first, string second)
    {
        var (light, green, yellow) = Perceived(Parse(first));
        var (otherLight, otherGreen, otherYellow) = Perceived(Parse(second));
        return Math.Sqrt(Math.Pow(light - otherLight, 2) + Math.Pow(green - otherGreen, 2) + Math.Pow(yellow - otherYellow, 2));
    }

    // OKLab, https://bottosson.github.io/posts/oklab/
    private static (double Light, double Green, double Yellow) Perceived((byte Red, byte Green, byte Blue) color)
    {
        var (red, green, blue) = (Linear(color.Red), Linear(color.Green), Linear(color.Blue));
        var l = Math.Cbrt((0.4122214708 * red) + (0.5363325363 * green) + (0.0514459929 * blue));
        var m = Math.Cbrt((0.2119034982 * red) + (0.6806995451 * green) + (0.1073969566 * blue));
        var s = Math.Cbrt((0.0883024619 * red) + (0.2817188376 * green) + (0.6299787005 * blue));
        return (
            (0.2104542553 * l) + (0.7936177850 * m) - (0.0040720468 * s),
            (1.9779984951 * l) - (2.4285922050 * m) + (0.4505937099 * s),
            (0.0259040371 * l) + (0.7827717662 * m) - (0.8086757660 * s));
    }

    private static (byte Red, byte Green, byte Blue) Cover(
        (byte Red, byte Green, byte Blue) behind, ReadOnlySpan<(string Color, double Opacity)> layers)
    {
        foreach (var (color, opacity) in layers)
        {
            var top = Parse(color);
            behind = (Mix(top.Red, behind.Red, opacity), Mix(top.Green, behind.Green, opacity), Mix(top.Blue, behind.Blue, opacity));
        }

        return behind;
    }

    private static double Ratio(double first, double second) =>
        (Math.Max(first, second) + 0.05) / (Math.Min(first, second) + 0.05);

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
