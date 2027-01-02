using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using ShintView.App.Controls;
using ShintView.App.Theme;
using ShintView.App.ViewModels;
using ShintView.Core.Hardware;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Screens;

public sealed class WaitingTests
{
    private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);

    private readonly SampleWatch _watch = new();

    public static TheoryData<Type> Marks => [typeof(SmallWait), typeof(ThinkingWait), typeof(ProgressRing)];

    [AvaloniaTheory]
    [MemberData(nameof(Marks))]
    public void AMarkMovesOnlyWhileItIsShown(Type kind)
    {
        var mark = (WorkMark)Activator.CreateInstance(kind)!;
        var holder = new Panel { Children = { mark } };
        var window = Show(holder, moves: true);
        Assert.True(mark.IsMoving);
        Assert.NotEqual(Picture(window), Later(window));

        holder.IsVisible = false;
        Assert.False(mark.IsMoving);
        holder.IsVisible = true;
        Assert.True(mark.IsMoving);
        window.WindowState = WindowState.Minimized;
        Assert.False(mark.IsMoving);
        window.WindowState = WindowState.Normal;
        Assert.True(mark.IsMoving);
        window.Hide();
        Assert.False(mark.IsMoving);
        window.Show();
        Assert.True(mark.IsMoving);
        holder.Children.Clear();
        Assert.False(mark.IsMoving);
        window.Close();
    }

    [AvaloniaTheory]
    [MemberData(nameof(Marks))]
    public void AMarkStaysStillButVisibleWhenWindowsAsksForFewerAnimations(Type kind)
    {
        var mark = (WorkMark)Activator.CreateInstance(kind)!;
        var window = Show(mark, moves: false);
        var still = Picture(window);
        Assert.False(mark.IsMoving);
        Assert.Equal(still, Later(window));
        mark.IsVisible = false;
        Scene.Settle();
        Assert.NotEqual(still, Picture(window));
        window.Close();
    }

    [AvaloniaFact]
    public void TheRingSaysItsRealProgressToAScreenReader()
    {
        var ring = new ProgressRing { Percent = 42 };
        var window = Show(ring, moves: false);
        var before = Picture(window);
        var peer = ControlAutomationPeer.CreatePeerForElement(ring);
        Assert.Equal(AutomationControlType.ProgressBar, peer.GetAutomationControlType());
        Assert.Equal(42, Assert.IsAssignableFrom<IRangeValueProvider>(peer).Value);
        ring.Percent = 80;
        Scene.Settle();
        Assert.NotEqual(before, Picture(window));
        window.Close();
    }

    [AvaloniaFact]
    public void AShortWaitShowsNothingAndALongSilenceIsSaid()
    {
        var waiting = new Waiting { Clock = _watch, Content = new TextBlock { Text = "…" } };
        var window = Show(waiting, moves: true);
        Assert.Equal(0, waiting.Opacity);
        waiting.IsVisible = false;
        Pass(Waiting.Delay);
        Assert.Equal(0, waiting.Opacity);

        waiting.IsVisible = true;
        waiting.Beat = 1;
        Pass(Waiting.Delay);
        Assert.Equal(1, waiting.Opacity);
        PassSeconds(20);
        waiting.Beat = 2;
        PassSeconds(20);
        Assert.Null(waiting.SilenceText);
        PassSeconds(10);
        Assert.Equal("Nothing new for 30 seconds. You can keep waiting.", waiting.SilenceText);
        PassSeconds(30);
        Assert.Equal("Nothing new for 60 seconds. You can keep waiting.", waiting.SilenceText);
        waiting.Beat = 3;
        Assert.Null(waiting.SilenceText);
        window.Close();
    }

    [AvaloniaFact]
    public void AComponentIsOnlyShownAsReadWhenItsReadingHasStarted()
    {
        using var scene = new Scene(clock: _watch);
        scene.Hardware.Queued.Add(PartKind.Screens);
        scene.Hardware.Slow.UnionWith([PartKind.Drives, PartKind.Screens]);
        var steps = scene.AnalyzeComponents().Steps.ToDictionary(step => step.Kind);
        Assert.True(steps[PartKind.Drives] is { IsReading: true, IsWaiting: false, Status: "Checking" });
        Assert.True(steps[PartKind.Screens] is { IsReading: false, IsWaiting: true, Status: "Waiting" });
        Assert.True(steps[PartKind.Memory] is { IsReading: false, IsWaiting: false, Status: "Done" });
        Assert.Single(scene.Window.GetVisualDescendants().OfType<SmallWait>(), mark => mark.IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public void TheStageOfTheAiIsTheRealOne()
    {
        using var scene = new Scene();
        scene.Connect();
        var stages = new List<string>();
        scene.Assistant.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(AssistantViewModel.Answer) && scene.Assistant.Answer is { } answer)
            {
                stages.Add(answer.StageText);
                answer.PropertyChanged += (_, part) =>
                {
                    if (part.PropertyName == nameof(AnswerViewModel.StageText) && answer.IsWorking)
                    {
                        stages.Add(answer.StageText);
                    }
                };
            }
        };
        scene.Ask("Which programs start with Windows?");
        Assert.Equal(["Reading your question", "Reading your PC", "Writing the answer"], stages.Distinct());
    }

    private static Window Show(Control content, bool moves)
    {
        Texts.Current.Use("en");
        var window = new Window { Width = 200, Height = 200, Content = content };
        window.Classes.Set("motion", moves);
        window.Show();
        Scene.Settle();
        return window;
    }

    private static byte[] Later(Window window)
    {
        Thread.Sleep(100);
        Scene.Settle();
        return Picture(window);
    }

    private static byte[] Picture(Window window)
    {
        using var picture = window.CaptureRenderedFrame()!;
        using var file = new MemoryStream();
        picture.Save(file, PngBitmapEncoderOptions.Default);
        return file.ToArray();
    }

    private void PassSeconds(int seconds)
    {
        for (var second = 0; second < seconds; second++)
        {
            Pass(Second);
        }
    }

    private void Pass(TimeSpan time)
    {
        _watch.Advance(time);
        Scene.Settle();
    }
}
