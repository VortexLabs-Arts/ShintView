namespace ShintView.Core.Languages;

public sealed class Formatter(Localizer localizer)
{
    private const char NoBreakSpace = '\u00A0';
    private const int Giga = 3;
    private static readonly string[] Units = ["unit.byte", "unit.kilo", "unit.mega", "unit.giga", "unit.tera"];

    public string Percent(double value)
    {
        var number = Math.Round(value).ToString("0", localizer.Culture);
        return localizer.Language == Localizer.French ? $"{number}{NoBreakSpace}%" : $"{number}%";
    }

    public string SmallPercent(double value) =>
        value is > 0 and < 1 ? localizer.Format("percent.lessThanOne", ("value", Percent(1))) : Percent(value);

    public string Size(long bytes)
    {
        double value = bytes;
        var unit = 0;
        while (value >= 1000 && unit < Units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        var format = unit > 0 && value < (unit >= Giga ? 99.95 : 9.95) ? "0.#" : "0";
        return $"{value.ToString(format, localizer.Culture)}{NoBreakSpace}{localizer[Units[unit]]}";
    }

    public string Speed(double bytesPerSecond) =>
        localizer.Format("unit.megaPerSecond", ("value", (bytesPerSecond / (1024 * 1024)).ToString("0.#", localizer.Culture)));

    public string Date(DateTime date) => date.ToString("d MMM yyyy", localizer.Culture);

    public string Day(DateTime date, DateTime now)
    {
        if (date.Date == now.Date || date.Date == now.Date.AddDays(-1))
        {
            return localizer[date.Date == now.Date ? "day.today" : "day.yesterday"];
        }

        var day = date.ToString(date.Year == now.Year ? "dddd d MMMM" : "dddd d MMMM yyyy", localizer.Culture);
        return $"{char.ToUpper(day[0], localizer.Culture)}{day[1..]}";
    }

    public string Moment(DateTime time) => time.ToString("d MMM, HH:mm", localizer.Culture);

    public string Hour(DateTime time) => time.ToString("t", localizer.Culture);

    public string Minutes(int minutes) =>
        localizer.Format(minutes == 1 ? "duration.minute" : "duration.minutes", ("count", minutes.ToString(localizer.Culture)));

    public string Count(int count) => count.ToString("N0", localizer.Culture);
}
