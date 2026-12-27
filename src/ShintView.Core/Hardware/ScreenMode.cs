namespace ShintView.Core.Hardware;

public readonly record struct ScreenMode(int Width, int Height, int Colors, int Hertz, bool IsInterlaced)
{
    private const int WindowsChooses = 1;

    public static int? BestHertz(ScreenMode used, IEnumerable<ScreenMode> possible)
    {
        var best = possible
            .Where(mode => mode with { Hertz = used.Hertz } == used && mode.Hertz > WindowsChooses)
            .Select(mode => mode.Hertz)
            .DefaultIfEmpty()
            .Max();
        return best == 0 ? null : best;
    }
}
