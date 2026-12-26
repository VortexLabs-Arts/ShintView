using System.Drawing;
using FlaUI.Core.Definitions;
using ShintView.Core.Settings;
using ShintView.Core.Widgets;
using static ShintView.Windows.Tests.WindowsDesk;

namespace ShintView.Windows.Tests;

public sealed class CreatedWidgetTests(ITestOutputHelper output)
{
    private const int OutlineOnBothSides = 2;
    private static readonly int[] Zooms = [100, 125, 150, 175];
    private static readonly string[] Models =
        ["Minimal", "Numbers only", "Gaming", "Work", "Charts", "Rings", "See everything", "Disk", "looks 1", "looks 2", "looks 3"];

    [Fact]
    public void AWidgetMadeInTheWorkshopSurvivesACrashAndReachesTheDesktop()
    {
        WindowsZoom.SeeRealPixels();
        WidgetDesign made;
        using (var app = new RunningApp(settings: new AppSettings { HasFinishedWelcome = true, ShowsWidget = false }))
        {
            app.Click("Widget", ControlType.ListItem);
            app.Click("Create my own", ControlType.Button);
            app.Click("Work", ControlType.Button);
            app.Click("Catalogue");
            app.Click("Graphics", ControlType.ListItem);
            app.Click("Ring", ControlType.Button);
            Thread.Sleep(1000);
            RunningApp.Capture("1 atelier avant l'arret brutal");
            app.Process.Kill();
            app.Process.WaitForExit();
            made = Saved().WorkInProgress?.Design ?? throw new InvalidOperationException("Nothing was kept.");
            Assert.Contains(made.Pieces, piece => piece is { Value: PieceValue.Graphics, Look: PieceLook.Ring });
        }

        using var again = new RunningApp(isFirstLaunch: false);
        again.Click("Widget", ControlType.ListItem);
        again.Click("Create my own", ControlType.Button);
        again.Click("Continue my widget", ControlType.Button);
        Thread.Sleep(1000);
        RunningApp.Capture("2 atelier apres l'arret brutal");
        again.Click("Put on the desktop", ControlType.Button);
        var widget = WaitForWidget();
        Thread.Sleep(2000);
        var saved = Saved();
        Assert.True(made.LooksLike(saved.Widget.Design!));
        Assert.Null(saved.WorkInProgress);
        again.Window.Close();
        Thread.Sleep(1000);

        using var zoom = new WindowsZoom();
        foreach (var percent in Zooms)
        {
            WindowsZoom.Change(percent);
            var expected = new SizeF((float)(made.Width + OutlineOnBothSides) * percent / 100, (float)(made.Height + OutlineOnBothSides) * percent / 100);
            Assert.True(
                Until(() => Math.Abs(AreaOf(widget).Width - expected.Width) <= 1 && Math.Abs(AreaOf(widget).Height - expected.Height) <= 1),
                $"{percent} %: {AreaOf(widget)}, expected {expected}");
            Assert.True(ColorsIn(AreaOf(widget)) > 20, "the widget is not drawn");
            RunningApp.Capture($"3 widget de l'atelier a {percent} %");
            output.WriteLine($"{percent} %: {AreaOf(widget)}");
        }

        again.Quit();
    }

    [Theory]
    [InlineData(100)]
    [InlineData(125)]
    [InlineData(150)]
    [InlineData(175)]
    [InlineData(200)]
    public void TheDesktopWidgetIsIdenticalToItsPreview(int percent)
    {
        WindowsZoom.SeeRealPixels();
        using var zoom = new WindowsZoom();
        var isOffered = percent <= WindowsZoom.Largest;
        if (!isOffered)
        {
            output.WriteLine($"This screen stops at {WindowsZoom.Largest} %: the two windows receive the message that Windows sends for {percent} %.");
        }

        WindowsZoom.Change(isOffered ? percent : 100);
        var problems = new List<string>();
        foreach (var model in Models)
        {
            using var program = new TestProgram("preview", model, percent is 100 or 150 or 200 ? "light" : "dark", $"{percent}");
            program.WaitForWindow();
            string[] words = [];
            Assert.True(Until(() => (words = TitleOf(program).Split(' ')) is ["Ready", ..]));
            var numbers = words[1..].Select(word => double.Parse(word, null)).ToArray();
            Assert.Equal(percent / 100.0, numbers[6]);
            var size = new Size((int)(numbers[4] * numbers[6]), (int)(numbers[5] * numbers[6]));
            Assert.True(numbers[2] >= numbers[0] + size.Width && numbers[2] + size.Width <= ScreenSize().Width, $"{model} does not fit on the screen");
            Assert.True(numbers[3] + size.Height <= ScreenSize().Height, $"{model} does not fit on the screen");
            using var preview = FlaUI.Core.Capturing.Capture.Rectangle(new Rectangle((int)numbers[0], (int)numbers[1], size.Width, size.Height));
            using var widget = FlaUI.Core.Capturing.Capture.Rectangle(new Rectangle((int)numbers[2], (int)numbers[3], size.Width, size.Height));
            RunningApp.Capture($"4 apercu a gauche, bureau a droite, {model} a {percent} %");
            var (different, largest) = Compare(preview.Bitmap, widget.Bitmap);
            output.WriteLine($"{model}: {size.Width}x{size.Height}, {different:0.000} % of the points differ, by {largest} of 255 at most");
            if (different > 0.1)
            {
                problems.Add($"{model}: {different:0.00} %");
            }
        }

        Assert.Empty(problems);
    }

    private static string TitleOf(TestProgram program)
    {
        program.Process.Refresh();
        return program.Process.MainWindowTitle;
    }

    private static AppSettings Saved()
    {
        var loaded = new SettingsFile(Path.Combine(Places.Settings, "settings.json")).Load();
        Assert.False(loaded.WasRepaired);
        return loaded.Settings;
    }

    private static (double Percent, int Largest) Compare(Bitmap first, Bitmap second)
    {
        const int Visible = 8;
        var (different, largest) = (0, 0);
        for (var y = 0; y < first.Height; y++)
        {
            for (var x = 0; x < first.Width; x++)
            {
                var (one, two) = (first.GetPixel(x, y), second.GetPixel(x, y));
                var gap = Math.Max(Math.Abs(one.R - two.R), Math.Max(Math.Abs(one.G - two.G), Math.Abs(one.B - two.B)));
                largest = Math.Max(largest, gap);
                different += gap > Visible ? 1 : 0;
            }
        }

        return (100.0 * different / (first.Width * first.Height), largest);
    }
}
