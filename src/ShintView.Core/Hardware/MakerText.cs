using System.Text.RegularExpressions;

namespace ShintView.Core.Hardware;

public static partial class MakerText
{
    private const int LongestName = 40;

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

    /// <summary>The maker of a memory module, or null when the PC gives a code or a filler instead of a name.</summary>
    public static string? CleanMemoryMaker(string? text) =>
        Clean(text) is { Length: <= LongestName } name && ReadableMaker().IsMatch(name) && !OnlyCode().IsMatch(name) && !MemoryFiller().IsMatch(name) ? name : null;

    public static string? CleanReference(string? text) =>
        Clean(text) is { Length: <= LongestName } reference && ReadableReference().IsMatch(reference) && !MemoryFiller().IsMatch(reference) ? reference : null;

    [GeneratedRegex(@"\((?:R|TM|C)\)|[®™©]|\s@.*$|\sCPU\b|\s[\w-]+-Core Processor\b|\sw(?:/|ith)\s.*Graphics\b", RegexOptions.IgnoreCase)]
    private static partial Regex Decorations();

    [GeneratedRegex(@"^(?:type ?\d+ - .*|(?:base ?)?board (?:product name|manufacturer|vendor name|version)\d*)$", RegexOptions.IgnoreCase)]
    private static partial Regex BoardFiller();

    [GeneratedRegex(@"[\s\p{Cc}]+")]
    private static partial Regex Blanks();

    [GeneratedRegex(@"^(?:[\W_]+|[0fFxX]+)$")]
    private static partial Regex NoLetterOrDigit();

    [GeneratedRegex(@"^(?=.*[A-Za-z]{2})[A-Za-z .,&()+-]+$")]
    private static partial Regex ReadableMaker();

    [GeneratedRegex(@"^(?=.*[A-Za-z0-9]{3})[A-Za-z0-9 ._/+-]+$")]
    private static partial Regex ReadableReference();

    [GeneratedRegex(@"^[0-9A-F]+$", RegexOptions.IgnoreCase)]
    private static partial Regex OnlyCode();

    [GeneratedRegex(@"manufacturer|vendor|part ?num|dimm|\bbank\b|jedec|module|unknown|undefined|specified|empty|\bnone\b|\bnull\b|\bo\.?e\.?m\b", RegexOptions.IgnoreCase)]
    private static partial Regex MemoryFiller();
}
