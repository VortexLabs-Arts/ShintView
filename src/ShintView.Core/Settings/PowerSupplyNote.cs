using System.Globalization;

namespace ShintView.Core.Settings;

/// <summary>What the user writes about the power supply, because a PC cannot recognize it.</summary>
public sealed record PowerSupplyNote(string? Maker, int? Watts)
{
    public const int LongestMaker = 40;
    private const int MostWatts = 5000;

    public bool IsValid =>
        (Maker is not null || Watts is not null)
        && (Maker is null || (Maker.Length is > 0 and <= LongestMaker && Maker == Maker.Trim() && !Maker.Any(char.IsControl)))
        && Watts is null or (> 0 and <= MostWatts);

    /// <summary>The note, or null when nothing useful is written or when the watts are not a number.</summary>
    public static PowerSupplyNote? From(string maker, string watts)
    {
        var number = watts.Trim().TrimEnd('W', 'w').Trim();
        var hasNumber = int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var value);
        var note = new PowerSupplyNote(maker.Trim() is { Length: > 0 } name ? name : null, hasNumber ? value : null);
        return (hasNumber || number.Length == 0) && note.IsValid ? note : null;
    }
}
