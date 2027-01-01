using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using ShintView.App.Desktop;
using ShintView.App.ViewModels;
using ShintView.Core.Alerts;
using ShintView.Core.Hardware;
using ShintView.Core.Services;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Screens;

public sealed class ComponentsTests
{
    private readonly SampleWatch _watch = new();

    [AvaloniaFact]
    public void NothingIsReadBeforeTheButtonIsPressed()
    {
        using var scene = new Scene(clock: _watch);
        scene.GoTo(scene.Shell.Components);
        Assert.True(scene.Shell.Components.IsEmpty);
        Assert.Contains("Analyze my components", Shown(scene));
        Assert.Empty(scene.Hardware.Asked);

        scene.AnalyzeComponents();
        Assert.Equal(Enum.GetValues<PartKind>(), scene.Hardware.Asked);
        Assert.Contains("Analyze again", Shown(scene));
        Assert.Contains("1 thing to look at", Shown(scene));
        Assert.DoesNotContain("not checked", scene.Shell.Components.Date, StringComparison.Ordinal);
        scene.GoTo(scene.Shell.Home);
        scene.GoTo(scene.Shell.Components);
        Assert.Equal(Enum.GetValues<PartKind>().Length, scene.Hardware.Asked.Count);
    }

    [AvaloniaFact]
    public void ABlockedCheckIsGivenUpAndTheOthersAreKept()
    {
        using var scene = new Scene(clock: _watch);
        scene.Hardware.Slow.Add(PartKind.Drives);
        var components = scene.AnalyzeComponents();
        Assert.True(components.IsLoading);
        var blocked = Assert.Single(components.Steps, step => !step.IsDone);
        Assert.Equal((PartKind.Drives, "Checking"), (blocked.Kind, blocked.Status));

        Pass(ComponentsViewModel.LongestCheck);
        Assert.True(components.IsReady);
        Assert.Equal("Not checked", blocked.Status);
        Assert.InRange(ComponentsViewModel.LongestCheck.TotalSeconds, 1, 9);
        Assert.Equal([CheckKind.DriveHealth, CheckKind.WindowsDrive], Rows(components, CheckResult.Unknown).Select(row => row.Kind));
        Assert.EndsWith(" · 2 points not checked", components.Date, StringComparison.Ordinal);
        Assert.Contains(Rows(components, CheckResult.Good), row => row.Kind == CheckKind.MemorySpeed);

        components.AnalyzeCommand.Execute(null);
        Scene.Settle();
        Assert.Single(scene.Hardware.Asked, PartKind.Drives);
        Assert.Equal(2, scene.Hardware.Asked.Count(kind => kind == PartKind.Memory));
    }

    [AvaloniaFact]
    public void AStoppedOrFailedAnalysisKeepsTheOneBefore()
    {
        using var scene = new Scene(clock: _watch);
        var news = new List<AnalysisNews>();
        scene.Shell.Components.Told += news.Add;
        var components = scene.AnalyzeComponents();
        var before = components.Analysis;
        Assert.Single(news);

        _watch.Advance(TimeSpan.FromSeconds(5));
        scene.Hardware.Slow.Add(PartKind.Screens);
        components.AnalyzeCommand.Execute(null);
        Scene.Settle();
        Assert.Contains("Stop", Shown(scene));
        components.AnalyzeCommand.Execute(null);
        components.AnalyzeCancelCommand.Execute(null);
        Scene.Settle();
        Assert.True(components.IsReady);
        Assert.Contains("Analysis stopped.", Shown(scene));
        Assert.Same(before, components.Analysis);
        Assert.Equal(before!.Time, scene.Analysis.Load()!.Time);

        scene.Hardware.Slow.Clear();
        scene.Hardware.Broken.UnionWith(Enum.GetValues<PartKind>());
        components.AnalyzeCommand.Execute(null);
        Pass(ComponentsViewModel.LongestCheck);
        Assert.Contains("Windows did not answer. Try again later.", Shown(scene));
        Assert.Same(before, components.Analysis);
        Assert.Single(news);
    }

    [AvaloniaFact]
    public void AnAnalysisThatSaysNothingNeverReplacesAGoodOne()
    {
        using var scene = new Scene();
        var components = scene.AnalyzeComponents();
        var before = components.Analysis;
        scene.Hardware.Broken.UnionWith(Enum.GetValues<PartKind>().Except([PartKind.Processor, PartKind.Board, PartKind.Windows, PartKind.Restart]));
        components.AnalyzeCommand.Execute(null);
        Scene.Settle();
        Assert.Same(before, components.Analysis);
        Assert.Contains("Windows did not answer. Try again later.", Shown(scene));
    }

    [AvaloniaFact]
    public void AFirstAnalysisThatIsStoppedShowsTheFirstScreenAgain()
    {
        using var scene = new Scene();
        scene.Hardware.Slow.Add(PartKind.Screens);
        var components = scene.AnalyzeComponents();
        components.AnalyzeCancelCommand.Execute(null);
        Scene.Settle();
        Assert.True(components.IsEmpty);
        Assert.Contains("Analysis stopped.", Shown(scene));
        Assert.Null(scene.Analysis.Load());
    }

    [AvaloniaTheory]
    [InlineData("0001-01-01T00:00:00+00:00", "3.00:00:00")]
    [InlineData("0001-01-01T00:00:00+00:00", "00:00:00")]
    [InlineData("9999-12-31T23:59:59.9999999+00:00", "3.00:00:00")]
    [InlineData("9999-12-31T23:59:59.9999999+00:00", "-3.00:00:00")]
    [InlineData("2026-03-14T15:42:00+01:00", "2000000.00:00:00")]
    [InlineData("2026-03-14T15:42:00+01:00", "10675199.02:48:05.4775807")]
    [InlineData("2026-03-14T15:42:00+01:00", "-3.00:00:00")]
    [InlineData("2026-03-14T15:42:00+01:00", "-10675199.02:48:05.4775808")]
    public void AnAnalysisWithAnImpossibleTimeIsIgnored(string time, string since)
    {
        var place = Path.Combine(Directory.CreateTempSubdirectory("shintview-").FullName, "components.json");
        File.WriteAllText(
            place,
            $$$"""{"Format":1,"Analysis":{"Time":"{{{time}}}","Parts":[{"$type":"Restart","Since":"{{{since}}}"},{"$type":"Update","WaitsForRestart":true}]}}""");
        using var scene = new Scene(analysis: new AnalysisFile(place));
        scene.Shell.Home.Extras!.CopyDiagnosis.Execute(null);
        Scene.Settle();
        Assert.Contains("State of my PC", scene.Shell.Dialog!.Excerpt, StringComparison.Ordinal);
        Assert.DoesNotContain("Analysis of", scene.Shell.Dialog.Excerpt, StringComparison.Ordinal);

        scene.GoTo(scene.Shell.Components);
        Assert.True(scene.Shell.Components.IsEmpty);
        Assert.Contains("Analyze my components", Shown(scene));
        scene.AnalyzeComponents();
        Assert.Contains("Analyze again", Shown(scene));
    }

    [AvaloniaFact]
    public void TheLastAnalysisIsShownAfterARestartThenErased()
    {
        AnalysisFile file;
        using (var first = new Scene(clock: _watch))
        {
            file = first.Analysis;
            first.AnalyzeComponents();
        }

        using var scene = new Scene(analysis: file);
        scene.GoTo(scene.Shell.Components);
        Assert.Equal("Analysis of 14 Mar 2026 at 3:42 PM", scene.Shell.Components.Date.Replace('\u202F', ' ').Replace('\u00A0', ' '));
        Assert.Contains(scene.Shell.Components.Date, Shown(scene));
        Assert.Contains("Intel Core i7-13700K", scene.Shell.Components.Sheet, StringComparison.Ordinal);
        Assert.Empty(scene.Hardware.Asked);

        scene.Shell.Components.EraseCommand.Execute(null);
        Scene.Settle();
        Assert.True(scene.Shell.Components.IsEmpty);
        Assert.Null(file.Load());
        using var last = new Scene(analysis: file);
        last.GoTo(last.Shell.Components);
        Assert.True(last.Shell.Components.IsEmpty);
    }

    [AvaloniaFact]
    public void TheSixthAnalysisInAMinuteWaitsAndIsToldOnce()
    {
        using var scene = new Scene(clock: _watch);
        var notifications = Listen(scene, () => true);
        for (var turn = 0; turn < AnalysisLimit.MostPerPeriod; turn++)
        {
            scene.AnalyzeComponents();
        }

        var asked = scene.Hardware.Asked.Count;
        Assert.Empty(notifications);
        var components = scene.Shell.Components;
        for (var press = 0; press < 4; press++)
        {
            if (components.AnalyzeCommand.CanExecute(null))
            {
                components.AnalyzeCommand.Execute(null);
            }

            Pass(TimeSpan.FromSeconds(10));
        }

        Assert.Equal("Your components have not changed. Here is your last analysis.", Assert.Single(notifications).Text);
        Assert.Contains("Your components have not changed. Here is your last analysis.", Shown(scene));
        Assert.True(components.IsReady);
        Assert.Equal(asked, scene.Hardware.Asked.Count);

        Pass(TimeSpan.FromSeconds(21));
        Assert.False(components.HasMessage);
        scene.AnalyzeComponents();
        Assert.True(scene.Hardware.Asked.Count > asked);
        Assert.Single(notifications);
    }

    [AvaloniaFact]
    public void SilenceStopsTheNotificationsButNotTheMessageOfThePage()
    {
        using var scene = new Scene(clock: _watch);
        var notifications = Listen(scene, () => false);
        scene.Shell.Preferences.Quiet = Quiet.Always;
        for (var turn = 0; turn <= AnalysisLimit.MostPerPeriod; turn++)
        {
            scene.AnalyzeComponents();
        }

        Assert.Empty(notifications);
        Assert.Contains("Your components have not changed. Here is your last analysis.", Shown(scene));
    }

    [AvaloniaFact]
    public void TheEndIsToldOnlyToSomeoneWhoLeft()
    {
        using var scene = new Scene(clock: _watch);
        var isInFront = true;
        var notifications = Listen(scene, () => isInFront);
        scene.AnalyzeComponents();
        Assert.Empty(notifications);
        isInFront = false;
        scene.AnalyzeComponents();
        Assert.Equal(("The analysis is finished", "1 thing to look at"), Assert.Single(notifications));
        scene.OpenWorkshop();
        scene.Shell.OpenComponents();
        Assert.True(scene.Shell.IsMainShown);
        Assert.Same(scene.Shell.Components, scene.Shell.Current.Page);
    }

    [AvaloniaFact]
    public void EachPointExplainsItselfAndOpensItsPageOfWindows()
    {
        using var scene = new Scene(clock: _watch);
        scene.Hardware.Pc = ExamplePc.Laptop;
        var components = scene.AnalyzeComponents();
        Assert.Equal(["Security", "Hardware and speed"], components.Sections.Select(section => section.Title));
        Assert.Equal(["To look at", "Nothing to report"], components.Sections[0].Groups.Select(group => group.Title));
        Assert.Equal(["To look at", "Nothing to report", "Not checked"], components.Sections[1].Groups.Select(group => group.Title));
        Assert.Contains("It does not search for viruses.", components.Sections[0].Note, StringComparison.Ordinal);
        Assert.Contains("EDR", components.Sections[0].Note, StringComparison.Ordinal);
        Assert.Contains(components.Sections[0].Note!, Shown(scene));
        var watched = Rows(components, CheckResult.Watch);
        Assert.Equal([
            CheckKind.WindowsUpdates, CheckKind.Update, CheckKind.Encryption, CheckKind.MemoryIntegrity,
            CheckKind.Devices, CheckKind.Power, CheckKind.Restart], watched.Select(row => row.Kind));
        Assert.Equal("7 things to look at", components.Headline);
        Assert.All(watched, row => Assert.True(row.IsOpen));
        Assert.All(Rows(components, CheckResult.Good), row => Assert.Equal("Nothing to do.", row.Todo));
        foreach (var row in watched.Where(row => row.HasPage))
        {
            row.OpenPageCommand.Execute(null);
        }

        Assert.Equal([
            WindowsPage.Update, WindowsPage.Update, WindowsPage.Encryption, WindowsPage.Security, WindowsPage.Drivers, WindowsPage.Power], scene.Pages.Opened);
    }

    [AvaloniaFact]
    public void ASilentWindowsLeavesSecurityUnchecked()
    {
        using var scene = new Scene(clock: _watch);
        scene.Hardware.Broken.UnionWith([
            PartKind.Protection, PartKind.Windows, PartKind.Update, PartKind.InstalledUpdates, PartKind.WaitingUpdates, PartKind.Security]);
        var components = scene.AnalyzeComponents();
        var group = Assert.Single(components.Sections[0].Groups);
        Assert.Equal(("Not checked", 11), (group.Title, group.Rows.Count));
        Assert.EndsWith(" · 11 points not checked", components.Date, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task TheDiagnosisAndTheAssistantGiveTheDateOfTheAnalysis()
    {
        using var scene = new Scene(clock: _watch);
        Assert.DoesNotContain("Analysis of", await ReportAsync(scene), StringComparison.Ordinal);
        scene.Hardware.Pc = ExamplePc.OldTower;
        scene.AnalyzeComponents();
        var report = await ReportAsync(scene);
        Assert.Contains("Analysis of 14 Mar 2026", report, StringComparison.Ordinal);
        Assert.Contains("- Windows disk: Windows is on a hard disk, slower than an SSD.", report, StringComparison.Ordinal);

        scene.OpenAssistant();
        await scene.Assistant.AskReadyAsync(Core.Assistant.AssistantTopic.Slowness);
        var note = scene.Assistant.Answer!.Note!;
        Assert.StartsWith("Analysis of 14 Mar 2026", note, StringComparison.Ordinal);
        Assert.Contains("Windows is on a hard disk", note, StringComparison.Ordinal);
        Assert.DoesNotContain("Network cable", note, StringComparison.Ordinal);
    }

    private static async Task<string> ReportAsync(Scene scene) =>
        await DiagnosisReport.WriteAsync(scene.Shell.Home.Reading!, scene.Hardware, scene.Shell.Components.Analysis);

    private static List<(string Title, string Text)> Listen(Scene scene, Func<bool> isInFront)
    {
        var notifications = new List<(string, string)>();
        scene.Shell.Components.Told += new AnalysisNotice(
            scene.Shell.Components, scene.Shell.Preferences, isInFront, (title, text) => notifications.Add((title, text))).Tell;
        return notifications;
    }

    private static IReadOnlyList<CheckRow> Rows(ComponentsViewModel components, CheckResult result) =>
        [.. components.Sections.SelectMany(section => section.Groups).SelectMany(group => group.Rows).Where(row => row.Result == result)];

    private static string[] Shown(Scene scene) =>
        [.. scene.Window.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text ?? "")];

    private void Pass(TimeSpan time)
    {
        _watch.Advance(time);
        Scene.Settle();
    }
}
