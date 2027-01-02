namespace ShintView.Core.Assistant;

public enum AiLevel
{
    Light,
    Balanced,
    Powerful,
}

/// <summary>What counts to run an AI: the memory of the PC, and the one of its biggest graphics card.</summary>
public readonly record struct PcStrength(long Memory, long Graphics);

/// <summary>Which AI for which PC.</summary>
public static class AiAdvice
{
    private const double Comfortable = 0.4;
    private const double Possible = 0.7;

    // Windows and the open programs keep a part of the graphics card for themselves.
    private const double UsableGraphics = 0.85;

    public static bool IsFast(LocalModel model, PcStrength pc) => model.MemoryNeeded <= pc.Graphics * UsableGraphics;

    public static AiFit FitFor(LocalModel model, PcStrength pc) => ((double)model.MemoryNeeded / pc.Memory) switch
    {
        _ when IsFast(model, pc) => AiFit.Good,
        <= Comfortable => AiFit.Good,
        <= Possible => AiFit.Heavy,
        _ => AiFit.TooHeavy,
    };

    /// <summary>The highest tested level that the graphics card holds. Without such a card, the lightest one: the others answer too slowly.</summary>
    public static SuggestedAi? Best(IReadOnlyList<SuggestedAi> suggestions, PcStrength pc)
    {
        var tested = suggestions.Where(one => one.IsTested).OrderBy(one => one.Level).ToArray();
        return tested.LastOrDefault(one => IsFast(one.Model, pc)) ?? tested.FirstOrDefault(one => FitFor(one.Model, pc) != AiFit.TooHeavy);
    }
}
