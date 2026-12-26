namespace ShintView.App.Controls;

public static class CurveScale
{
    public const double Step = 25;

    private const double Smallest = 1;
    private const double Largest = 4;

    public static int StepsFor(IReadOnlyList<double> percents) =>
        (int)Math.Clamp(Math.Ceiling(percents.DefaultIfEmpty().Max() / Step), Smallest, Largest);
}
