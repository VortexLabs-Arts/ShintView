using ShintView.App.Theme;
using ShintView.App.ViewModels;
using ShintView.Core.Settings;
using ShintView.Core.Widgets;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Rules;

public sealed class WidgetPlacementTests
{
    private static readonly DeskScreen Main = new(new(0, 0, 1920, 1080), new(0, 0, 1920, 1040), 1);
    private static readonly DeskScreen Large = new(new(1920, -200, 3840, 2160), new(1920, -200, 3840, 2100), 1.5);
    private static readonly WidgetPlace Aligned = new() { StaysOnTop = true };

    [Theory]
    [InlineData(30, 5, WidgetCorner.TopLeft, 16, 16)]
    [InlineData(1700, 40, WidgetCorner.TopRight, 1704, 16)]
    [InlineData(-300, 1000, WidgetCorner.BottomLeft, 16, 924)]
    [InlineData(1690, 900, WidgetCorner.BottomRight, 1704, 924)]
    public void CloseToACornerBothMarginsAreTheSame(int x, int y, WidgetCorner corner, int left, int top) =>
        Assert.Equal(Aligned with { Corner = corner, X = left, Y = top }, Settle(Aligned, x, y));

    [Theory]
    [InlineData(700, 5)]
    [InlineData(16, 400)]
    [InlineData(60, 60)]
    public void AwayFromACornerTheWidgetStaysWhereItIsDropped(int x, int y) =>
        Assert.Equal(Aligned with { Corner = WidgetCorner.Free, X = x, Y = y }, Settle(Aligned, x, y));

    [Fact]
    public void WithoutTheAlignmentACornerChangesNothing()
    {
        var free = Aligned with { AlignsToCorners = false };
        Assert.Equal(free with { Corner = WidgetCorner.Free, X = 20, Y = 12 }, Settle(free, 20, 12));
    }

    [Fact]
    public void TheWidgetNeverLeavesTheScreenNorCoversTheTaskbar()
    {
        var free = Aligned with { AlignsToCorners = false };
        Assert.Equal((0, 940), PlaceOf(Settle(free, -500, 5000, [Main])));
        Assert.Equal((1720, 0), PlaceOf(Settle(free, 1750, -80, [Main])));
    }

    [Fact]
    public void AnEnlargedSecondScreenHasItsOwnCorners()
    {
        var place = Settle(Aligned, 1950, -190);
        Assert.Equal((WidgetCorner.Free, 1944, -176), (place.Corner, place.X, place.Y));
        place = Settle(Aligned, 5400, 1700);
        Assert.Equal((WidgetCorner.Free, 5760 - 300 - 24, 1900 - 150 - 24), (place.Corner, place.X, place.Y));
        Assert.Equal(
            (place.X, place.Y), WidgetPlacement.Locate(place, 300, 150, 16, Main.Free, [Main.Free, Large.Free]));
    }

    [Fact]
    public void TheWidgetComesBackAfterAnHourEvenAfterARestart()
    {
        var clock = new SampleClock(new DateTimeOffset(2026, 3, 14, 18, 20, 0, TimeSpan.Zero));
        var place = Aligned with { Corner = WidgetCorner.Free, X = 300, Y = 200 };
        var before = new Preferences(new AppSettings { WidgetPlace = place }, clock);
        before.HideWidget(isForAnHour: true);
        Assert.Contains(Texts.Format.Hour(clock.Now.AddHours(1).LocalDateTime), before.HiddenWidgetText, StringComparison.Ordinal);

        var after = new Preferences(before.ToSettings(), clock);
        clock.Now += TimeSpan.FromMinutes(59);
        after.ShowWidgetOnceItIsTime();
        Assert.False(after.ShowsWidget);
        clock.Now += TimeSpan.FromMinutes(1);
        after.ShowWidgetOnceItIsTime();
        Assert.True(after.ShowsWidget);
        Assert.Equal((null, place), (after.WidgetHiddenUntil, after.WidgetPlace));
    }

    [Fact]
    public void AWidgetHiddenForGoodNeverComesBackAlone()
    {
        var clock = new SampleClock(new DateTimeOffset(2026, 3, 14, 18, 20, 0, TimeSpan.Zero));
        var preferences = new Preferences(new AppSettings(), clock);
        preferences.HideWidget(isForAnHour: false);
        clock.Now += TimeSpan.FromDays(40);
        preferences.ShowWidgetOnceItIsTime();
        Assert.False(preferences.ShowsWidget);
    }

    [Fact]
    public void AClockSetBackDoesNotKeepTheWidgetHidden()
    {
        var clock = new SampleClock(new DateTimeOffset(2026, 3, 14, 18, 20, 0, TimeSpan.Zero));
        var preferences = new Preferences(new AppSettings(), clock);
        preferences.HideWidget(isForAnHour: true);
        clock.Now -= TimeSpan.FromDays(2);
        preferences.ShowWidgetOnceItIsTime();
        Assert.True(preferences.ShowsWidget);
    }

    private static WidgetPlace Settle(WidgetPlace place, int x, int y, IReadOnlyList<DeskScreen>? screens = null) =>
        WidgetPlacement.Settle(place, x, y, 200, 100, screens ?? [Main, Large]);

    private static (int X, int Y) PlaceOf(WidgetPlace place) => (place.X, place.Y);
}
