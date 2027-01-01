using System.Text.RegularExpressions;

namespace ShintView.Core.Programs;

public sealed record SoftwareUpdate(string Id, string Name, string Version, string NewVersion);

public enum SoftwareSearchResult
{
    Done,
    NoTool,
    Failed,
}

public sealed record SoftwareSearch(SoftwareSearchResult Result, IReadOnlyList<SoftwareUpdate> Updates)
{
    /// <summary>Updates that winget announced with a shortened name or an unknown form: they cannot be chosen safely.</summary>
    public int Unreadable { get; init; }
}

public enum SoftwareOutcome
{
    Updated,
    AfterRestart,
    Cancelled,
    InUse,
    Busy,
    AsksForLicense,
    NotGenuine,
    NoSpace,
    NoNetwork,
    Blocked,
    NotPossible,
    Failed,
}

/// <summary>Reads the table and the codes of winget, the official tool of Microsoft. Its words change with the language, its columns do not.</summary>
public static partial class WingetAnswer
{
    private const char Shortened = '…';
    private const int NothingFound = unchecked((int)0x8A150014);
    private const int NothingNewer = unchecked((int)0x8A15002B);

    public static SoftwareSearch ReadSearch(int code, string text)
    {
        var isInTable = false;
        var unreadable = 0;
        var updates = new List<SoftwareUpdate>();
        foreach (var line in text.Split('\n').Select(line => line[(line.LastIndexOf('\r', Math.Max(0, line.Length - 2)) + 1)..].Trim()))
        {
            if (Rule().IsMatch(line))
            {
                isInTable = true;
            }
            else if (isInTable && Row().Match(line) is { Success: true } row)
            {
                updates.Add(new SoftwareUpdate(row.Groups[2].Value, PlainName.Of(row.Groups[1].Value), row.Groups[3].Value, row.Groups[4].Value));
            }
            else if (isInTable && (line.Contains(Shortened, StringComparison.Ordinal) || Package().IsMatch(line)))
            {
                unreadable++;
            }
        }

        var isDone = code is 0 or NothingFound or NothingNewer;
        return new SoftwareSearch(isDone ? SoftwareSearchResult.Done : SoftwareSearchResult.Failed, isDone ? [.. updates.DistinctBy(update => update.Id)] : [])
        {
            Unreadable = unreadable,
        };
    }

    public static SoftwareOutcome ReadOutcome(int code) => unchecked((uint)code) switch
    {
        0 => SoftwareOutcome.Updated,
        0x8A150109 or 0x8A15010B => SoftwareOutcome.AfterRestart,
        0x8A15010C => SoftwareOutcome.Cancelled,
        0x8A150101 or 0x8A150103 or 0x8A150111 => SoftwareOutcome.InUse,
        0x8A150102 or 0x8A15006D or 0x8A15010A => SoftwareOutcome.Busy,
        0x8A150041 or 0x8A150046 => SoftwareOutcome.AsksForLicense,
        0x8A150011 or 0x8A15002D or 0x8A15002E or 0x8A15005E or 0x8A150060 => SoftwareOutcome.NotGenuine,
        0x8A150105 => SoftwareOutcome.NoSpace,
        0x8A150107 or 0x8A150008 or 0x8A150045 or 0x8A15004B => SoftwareOutcome.NoNetwork,
        0x8A15010F or 0x8A150068 => SoftwareOutcome.Blocked,
        0x8A150010 or 0x8A150014 or 0x8A150016 or 0x8A150017 or 0x8A15002B or 0x8A15004F or 0x8A150113 or 0x8A150114 => SoftwareOutcome.NotPossible,
        _ => SoftwareOutcome.Failed,
    };

    [GeneratedRegex("^-{20,}$", RegexOptions.CultureInvariant)]
    private static partial Regex Rule();

    [GeneratedRegex(@"\s(?=\S*[A-Za-z])[A-Za-z0-9][\w+-]*(\.[\w+-]+)+\s", RegexOptions.CultureInvariant)]
    private static partial Regex Package();

    [GeneratedRegex(@"^([^…]*[^\s…])\s+((?=\S*[A-Za-z])[A-Za-z0-9][\w+-]*(?:\.[\w+-]+)+)\s+((?:[<>] )?[^\s…]+)\s+([A-Za-z0-9][^\s…]*)$", RegexOptions.CultureInvariant)]
    private static partial Regex Row();
}
