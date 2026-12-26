using System.Text.RegularExpressions;

namespace ShintView.Core.Hardware;

public static partial class MakerText
{
    private static readonly string[] Fillers =
    [
        "to be filled by o.e.m", "to be filled by oem", "filled by o.e.m", "filled by oem", "default string", "product name", "system manufacturer",
        "system product name", "system version", "no asset information", "not defined", "not applicable", "not specified", "not available",
        "unknown", "undefined", "none", "null", "n/a", "o.e.m", "oem", "oem_unknown", "invalid", "empty", "type1productconfigid", "generic",
    ];

    public static string? Clean(string? text)
    {
        var clean = Blanks().Replace(text ?? "", " ").Trim();
        return clean.Length == 0
            || Fillers.Contains(clean.TrimEnd('.'), StringComparer.OrdinalIgnoreCase)
            || BoardFiller().IsMatch(clean)
            || NoLetterOrDigit().IsMatch(clean)
                ? null
                : clean;
    }

    public static string? CleanModel(string? text) => Clean(Decorations().Replace(text ?? "", ""));

    [GeneratedRegex(@"\((?:R|TM|C)\)|[®™©]|\s@.*$|\sCPU\b|\s[\w-]+-Core Processor\b|\sw(?:/|ith)\s.*Graphics\b", RegexOptions.IgnoreCase)]
    private static partial Regex Decorations();

    [GeneratedRegex(@"^(?:type ?\d+ - .*|(?:base ?)?board (?:product name|manufacturer|vendor name|version)\d*)$", RegexOptions.IgnoreCase)]
    private static partial Regex BoardFiller();

    [GeneratedRegex(@"[\s\p{Cc}]+")]
    private static partial Regex Blanks();

    [GeneratedRegex(@"^(?:[\W_]+|[0fFxX]+)$")]
    private static partial Regex NoLetterOrDigit();
}
