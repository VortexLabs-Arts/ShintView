using ShintView.App.Desktop;

namespace ShintView.Tests.Rules;

public sealed class FrontKeeperTests
{
    private static readonly TimeSpan LongAgo = TimeSpan.FromMinutes(1);

    private readonly FrontKeeper _keeper = new();
    private bool _isAnalyzing = true;
    private TimeSpan _now = TimeSpan.FromHours(3);

    [Fact]
    public void AWindowPutAheadByWindowsIsPassedEveryTime()
    {
        Assert.False(Look(Front.Nobody));
        Assert.True(Look(Front.Another));
        Assert.False(Look(Front.ShintView));
        Assert.True(Look(Front.Another));
        Assert.False(_keeper.IsOver);
    }

    [Fact]
    public void AnotherApplicationChosenByTheUserKeepsItsPlace()
    {
        StayFor(TimeSpan.FromSeconds(2));
        Assert.False(Look(Front.Another, TimeSpan.FromMilliseconds(80)));
        Assert.True(_keeper.IsOver);
        Assert.False(Look(Front.Another));
    }

    [Fact]
    public void TheAnswerGivenToWindowsIsNotAChoice()
    {
        Assert.True(Look(Front.Another, TimeSpan.FromMilliseconds(80)));
        Assert.False(_keeper.IsOver);
    }

    [Fact]
    public void AWindowThatJumpsAheadLongAfterTheAnswerIsPassedToo()
    {
        StayFor(TimeSpan.FromSeconds(30));
        Assert.True(Look(Front.Another));
    }

    [Fact]
    public void ShintViewNeverFightsForEver()
    {
        var returns = Enumerable.Range(0, 100).Count(_ => Look(Front.Another));
        Assert.InRange(returns, 3, 10);
        Assert.True(_keeper.IsOver);
    }

    [Fact]
    public void TheWindowIsStillHeldRightAfterTheEndOfTheAnalysis()
    {
        StayFor(TimeSpan.FromSeconds(5));
        _isAnalyzing = false;
        Assert.True(Look(Front.Another));
        StayFor(TimeSpan.FromSeconds(3));
        Assert.True(_keeper.IsOver);
    }

    [Fact]
    public void TheNormalAnalysisStartedAfterANoIsHeldToo()
    {
        _isAnalyzing = false;
        StayFor(TimeSpan.FromSeconds(1));
        _isAnalyzing = true;
        StayFor(TimeSpan.FromSeconds(30));
        Assert.True(Look(Front.Another));
    }

    [Fact]
    public void TheWindowBeneathIsChosenByAPressButNotByAMove()
    {
        StayFor(TimeSpan.FromSeconds(2));
        Assert.False(Point(100, TimeSpan.FromMilliseconds(10)));
        Assert.False(Point(140, TimeSpan.FromMilliseconds(10)));
        Assert.False(Point(140, TimeSpan.FromMilliseconds(110)));
        Assert.False(_keeper.IsOver);
        Assert.True(Point(140, TimeSpan.FromMilliseconds(10)));
        Assert.True(_keeper.IsOver);
        Assert.False(Point(140, TimeSpan.FromMilliseconds(10)));
    }

    [Fact]
    public void TheAnswerGivenToWindowsDoesNotChooseTheWindowBeneath()
    {
        Assert.False(Point(100, TimeSpan.FromMilliseconds(10)));
        Assert.False(Point(100, TimeSpan.FromMilliseconds(10)));
        Assert.False(_keeper.IsOver);
    }

    [Fact]
    public void TheWindowBeneathCanStillBeChosenAfterTheAnalysis()
    {
        StayFor(TimeSpan.FromSeconds(2));
        _isAnalyzing = false;
        for (var look = 0; look < 100; look++)
        {
            Assert.False(Point(100, LongAgo));
        }

        Assert.False(_keeper.IsOver);
        Assert.True(Point(100, TimeSpan.FromMilliseconds(10)));
    }

    [Fact]
    public void ShintViewTakesNoPlaceBackAfterTheAnalysis()
    {
        StayFor(TimeSpan.FromSeconds(2));
        _isAnalyzing = false;
        for (var look = 0; look < 100; look++)
        {
            Assert.False(Point(100, LongAgo));
        }

        Assert.False(Look(Front.Another));
        Assert.True(_keeper.IsOver);
    }

    private bool Point(int x, TimeSpan sinceLastInput)
    {
        Assert.False(Look(Front.ShintViewWithoutKeyboard, sinceLastInput));
        return _keeper.MustYield((1, x, 0), _now, sinceLastInput);
    }

    private void StayFor(TimeSpan time)
    {
        for (var end = _now + time; _now < end && !_keeper.IsOver;)
        {
            Assert.False(Look(Front.ShintView));
        }
    }

    private bool Look(Front front, TimeSpan? sinceLastInput = null)
    {
        _now += FrontKeeper.Pace;
        return _keeper.MustReturn(front, _isAnalyzing, _now, sinceLastInput ?? LongAgo);
    }
}
