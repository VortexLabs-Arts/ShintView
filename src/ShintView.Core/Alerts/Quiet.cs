namespace ShintView.Core.Alerts;

public enum Quiet
{
    Off,
    OneHour,
    UntilTomorrow,
    Always,
}

public static class QuietTime
{
    private const int MorningHour = 8;

    public static DateTimeOffset? EndOf(Quiet quiet, DateTimeOffset now) => quiet switch
    {
        Quiet.OneHour => now.AddHours(1),
        Quiet.UntilTomorrow => new DateTimeOffset(now.Date.AddDays(1).AddHours(MorningHour), now.Offset),
        _ => null,
    };

    public static bool HasEnded(Quiet quiet, DateTimeOffset? end, DateTimeOffset now) =>
        quiet is Quiet.OneHour or Quiet.UntilTomorrow && (end is null || now >= end);
}
