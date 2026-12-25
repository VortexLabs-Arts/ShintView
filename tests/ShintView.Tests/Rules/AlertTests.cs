using Avalonia.Headless.XUnit;
using ShintView.App.ViewModels;
using ShintView.Core.Alerts;
using ShintView.Core.Measures;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Rules;

public sealed class AlertTests
{
    private readonly AlertCenter _center = new();

    [Fact]
    public void TheSameAlertWaitsOneHour()
    {
        Assert.NotNull(Check(AlertLevel.High, 0));
        Assert.Null(Check(AlertLevel.High, 1));
        Assert.Null(Check(AlertLevel.Calm, 5));
        Assert.Null(Check(AlertLevel.High, 59));
        Assert.Null(Check(AlertLevel.Calm, 60));
        Assert.NotNull(Check(AlertLevel.High, 61));
    }

    [Fact]
    public void AWorseLevelIsAnotherAlertButABetterOneIsNot()
    {
        Assert.Equal(AlertLevel.Watch, Check(AlertLevel.Watch, 0)?.Level);
        Assert.Equal(AlertLevel.Critical, Check(AlertLevel.Critical, 1)?.Level);
        Assert.Null(Check(AlertLevel.High, 2));
    }

    [Fact]
    public void QuietMeansNoAlert()
    {
        Assert.Null(_center.Check(Memory(AlertLevel.Critical), SamplePc.Now, isQuiet: true));
        Assert.Null(Check(AlertLevel.Critical, 1));
    }

    [Theory]
    [InlineData(Quiet.OneHour, 59, true)]
    [InlineData(Quiet.OneHour, 61, false)]
    [InlineData(Quiet.UntilTomorrow, 9 * 60, true)]
    [InlineData(Quiet.UntilTomorrow, 17 * 60, false)]
    [InlineData(Quiet.Always, 100_000, true)]
    [InlineData(Quiet.Off, 0, false)]
    public void QuietEndsAlone(Quiet quiet, int minutes, bool isStillQuiet)
    {
        var clock = new SampleClock(new DateTimeOffset(2026, 3, 14, 15, 42, 0, TimeSpan.Zero));
        var preferences = new Preferences(clock: clock) { Quiet = quiet };
        var restarted = new Preferences(preferences.ToSettings(), clock);
        clock.Now += TimeSpan.FromMinutes(minutes);
        Assert.Equal(isStillQuiet, preferences.IsQuietNow());
        Assert.Equal(isStillQuiet, restarted.IsQuietNow());
        Assert.Equal(isStillQuiet ? quiet : Quiet.Off, preferences.Quiet);
    }

    [AvaloniaTheory]
    [InlineData(AlertSound.SmallBell)]
    [InlineData(AlertSound.Chime)]
    [InlineData(AlertSound.LowTwice)]
    [InlineData(AlertSound.Drop)]
    [InlineData(AlertSound.Wood)]
    [InlineData(AlertSound.Rising)]
    [InlineData(AlertSound.Glass)]
    [InlineData(AlertSound.Pulse)]
    public void EverySoundIsShortAndFollowsTheVolume(AlertSound sound)
    {
        using var file = Avalonia.Platform.AssetLoader.Open(new Uri($"avares://ShintView/Assets/Sounds/{sound}.wav"));
        using var copy = new MemoryStream();
        file.CopyTo(copy);
        var wave = copy.ToArray();
        var seconds = (wave.Length - 44) / 2d / 22050;
        Assert.InRange(seconds, 0.2, 1.5);
        Assert.InRange(Loudest(wave), 20_000, 25_000);
        Assert.InRange(Loudest(SoundFile.AtVolume(wave, 50)), 10_000, 12_500);
        Assert.Equal(0, Loudest(SoundFile.AtVolume(wave, 0)));
    }

    private static int Loudest(byte[] wave)
    {
        var loudest = 0;
        for (var index = 44; index < wave.Length; index += 2)
        {
            loudest = Math.Max(loudest, Math.Abs((int)BitConverter.ToInt16(wave, index)));
        }

        return loudest;
    }

    private static Verdict Memory(AlertLevel level) => level == AlertLevel.Calm
        ? Verdict.Fine
        : Verdict.Of(new Diagnosis(level, Measure.Memory, "memory.high.many"));

    private Diagnosis? Check(AlertLevel level, int minutes) =>
        _center.Check(Memory(level), SamplePc.Now.AddMinutes(minutes), isQuiet: false);
}
