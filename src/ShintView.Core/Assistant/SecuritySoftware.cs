using System.Globalization;

namespace ShintView.Core.Assistant;

internal static class SecuritySoftware
{
    private static readonly string[] Names =
        ["antivirus", "anti-virus", "anti virus", "antimalware", "defender", "pare-feu", "pare feu", "parefeu", "firewall", "bitlocker"];

    public static bool IsNamedIn(string question) => Names.Any(name => CultureInfo.InvariantCulture.CompareInfo.IndexOf(
        question, name, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0);
}
