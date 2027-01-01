namespace ShintView.Core.Measures;

public static class GraphicsLoad
{
    public static double? From(IReadOnlyList<(string Instance, double Value)>? engines)
    {
        if (engines is not { Count: > 0 })
        {
            return null;
        }

        var busiest = engines
            .GroupBy(engine => EngineOf(engine.Instance), engine => engine.Value)
            .Max(values => values.Sum());
        return Math.Clamp(busiest, 0, 100);
    }

    private static string EngineOf(string instance)
    {
        var start = instance.IndexOf("luid_", StringComparison.Ordinal);
        return start < 0 ? instance : instance[start..];
    }
}
