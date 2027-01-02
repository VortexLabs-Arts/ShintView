using ShintView.Core.Assistant;

namespace ShintView.Tests.Assistant;

public sealed class AiAdviceTests
{
    private const long Gigabyte = 1L << 30;

    private static readonly SuggestedAi[] Three =
    [
        Level(AiLevel.Light, 4, isTested: true), Level(AiLevel.Balanced, 7, isTested: true), Level(AiLevel.Powerful, 11, isTested: true),
    ];

    [Theory]
    [InlineData(4, 0, null)]
    [InlineData(8, 0, AiLevel.Light)]
    [InlineData(64, 0, AiLevel.Light)]
    [InlineData(4, 6, AiLevel.Light)]
    [InlineData(16, 4, AiLevel.Light)]
    [InlineData(16, 8, AiLevel.Light)]
    [InlineData(16, 10, AiLevel.Balanced)]
    [InlineData(32, 12, AiLevel.Balanced)]
    [InlineData(32, 16, AiLevel.Powerful)]
    public void ThePcDecides(int memory, int graphics, AiLevel? best) =>
        Assert.Equal(best, AiAdvice.Best(Three, new PcStrength(memory * Gigabyte, graphics * Gigabyte))?.Level);

    [Fact]
    public void AnAiThatIsNotTestedIsNeverAdvised()
    {
        SuggestedAi[] suggestions = [Three[0], Three[1], Three[2] with { IsTested = false }];
        Assert.Equal(AiLevel.Balanced, AiAdvice.Best(suggestions, new PcStrength(64 * Gigabyte, 24 * Gigabyte))!.Level);
        Assert.Null(AiAdvice.Best([Three[0] with { IsTested = false }], new PcStrength(64 * Gigabyte, 24 * Gigabyte)));
    }

    [Theory]
    [InlineData(4, 16, 0, AiFit.Good)]
    [InlineData(7, 16, 0, AiFit.Heavy)]
    [InlineData(12, 16, 0, AiFit.TooHeavy)]
    [InlineData(12, 16, 16, AiFit.Good)]
    public void TheFitCountsTheGraphicsCard(int needed, int memory, int graphics, AiFit fit) =>
        Assert.Equal(fit, AiAdvice.FitFor(Level(AiLevel.Light, needed, isTested: true).Model, new PcStrength(memory * Gigabyte, graphics * Gigabyte)));

    [Fact]
    public void ThereIsOneAiForEachLevel() => Assert.Equal(Enum.GetValues<AiLevel>(), SuggestedAi.All.Select(one => one.Level));

    private static SuggestedAi Level(AiLevel level, int needed, bool isTested) =>
        new(new LocalModel($"{level}", $"{level}", AiSoftware.Ollama, needed * Gigabyte, needed * Gigabyte), new Uri("https://ollama.com")) { Level = level, IsTested = isTested };
}
