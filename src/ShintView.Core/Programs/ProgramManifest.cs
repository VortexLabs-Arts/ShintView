using System.Text.RegularExpressions;

namespace ShintView.Core.Programs;

public static partial class ProgramManifest
{
    public static bool AsksForAdministrator(string manifest) => Level().IsMatch(Comment().Replace(manifest, ""));

    // The usual template of a manifest names every level in its comments.
    [GeneratedRegex("<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex Comment();

    [GeneratedRegex("""requestedExecutionLevel[^>]*\blevel\s*=\s*["'](requireAdministrator|highestAvailable)["']""", RegexOptions.IgnoreCase)]
    private static partial Regex Level();
}
