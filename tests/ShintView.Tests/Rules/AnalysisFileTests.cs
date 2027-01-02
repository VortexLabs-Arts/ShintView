using System.Text.Json;
using Avalonia.Headless.XUnit;
using ShintView.App.ViewModels;
using ShintView.Core.Hardware;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Rules;

public sealed class AnalysisFileTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("shintview-");

    private string Place => Path.Combine(_folder.FullName, "components.json");

    private AnalysisFile File => new(Place);

    public void Dispose() => _folder.Delete(recursive: true);

    [Fact]
    public void OnlyTheLastAnalysisIsKeptWhole()
    {
        Assert.Null(File.Load());
        File.Save(Of(ExamplePc.GamingTower));
        var last = Of(ExamplePc.Laptop);
        File.Save(last);
        var found = File.Load()!;
        Assert.Equal(last.Time, found.Time);
        Assert.Equal(JsonSerializer.Serialize(last), JsonSerializer.Serialize(found));
        Assert.DoesNotContain("i7-13700K", System.IO.File.ReadAllText(Place), StringComparison.Ordinal);
        Assert.Single(_folder.GetFiles());
    }

    [Fact]
    public void AnAnalysisOfThePreviousVersionStaysWithoutTheBrands()
    {
        System.IO.File.WriteAllText(Place, """{"Format":1,"Analysis":{"Time":"2026-03-14T15:42:00+00:00","Parts":[{"$type":"Memory","Total":34359738368,"Modules":2,"Slots":4}]}}""");
        Assert.Equal(new MemoryPart { Total = 32L << 30, Modules = 2, Slots = 4 }, Assert.Single(File.Load()!.Parts));
    }

    [Theory]
    [InlineData("""{"Format":1,"Analysis":{"Time":"2026-03-14T15:42:00+00:00","Parts":[{"$type":"Memory","Sticks":[null]}]}}""")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{")]
    [InlineData("not json at all")]
    [InlineData("""{"Format":0,"Analysis":{"Time":"2026-03-14T15:42:00+00:00","Parts":[{"$type":"Windows"}]}}""")]
    [InlineData("""{"Format":2,"Analysis":{"Time":"2026-03-14T15:42:00+00:00","Parts":[{"$type":"Windows"}]}}""")]
    [InlineData("""{"Format":1,"Analysis":null}""")]
    [InlineData("""{"Format":1,"Analysis":{"Time":"2026-03-14T15:42:00+00:00","Parts":[]}}""")]
    [InlineData("""{"Format":1,"Analysis":{"Time":"2026-03-14T15:42:00+00:00","Parts":[null]}}""")]
    [InlineData("""{"Format":1,"Analysis":{"Time":"yesterday","Parts":[{"$type":"Windows"}]}}""")]
    [InlineData("""{"Format":1,"Analysis":{"Time":"2026-03-14T15:42:00+00:00","Parts":[{"$type":"Unknown"}]}}""")]
    [InlineData("""{"Format":1,"Analysis":{"Time":"2026-03-14T15:42:00+00:00","Parts":[{"Edition":"no type"}]}}""")]
    [InlineData("""{"Format":1,"Analysis":{"Time":"2026-03-14T15:42:00+00:00","Parts":[{"$type":"Drives","Drives":null}]}}""")]
    [InlineData("""{"Format":1,"Analysis":{"Time":"2026-03-14T15:42:00+00:00","Parts":[{"$type":"Drives","Drives":[null]}]}}""")]
    [InlineData("""{"Format":1,"Analysis":{"Time":"2026-03-14T15:42:00+00:00","Parts":[{"$type":"Restart"}]}}""")]
    public void ADamagedOrOldFileIsIgnored(string text)
    {
        System.IO.File.WriteAllText(Place, text);
        Assert.Null(File.Load());
        File.Save(Of(ExamplePc.OldTower));
        Assert.NotNull(File.Load());
    }

    [AvaloniaFact]
    public void AGoodFileCutAnywhereNeverStopsShintView()
    {
        File.Save(Of(ExamplePc.GamingTower));
        var whole = System.IO.File.ReadAllBytes(Place);
        var random = new Random(3);
        for (var turn = 0; turn < 400; turn++)
        {
            var broken = whole[..random.Next(whole.Length + 1)];
            for (var change = 0; change < 3 && broken.Length > 0; change++)
            {
                broken[random.Next(broken.Length)] = (byte)random.Next(256);
            }

            System.IO.File.WriteAllBytes(Place, broken);
            if (File.Load() is { } analysis)
            {
                Assert.All(PcChecks.Of(analysis), check => Assert.NotEmpty(new CheckRow(check, analysis, new SamplePages()).Finding));
                Assert.All(Enum.GetValues<PartKind>().Where(kind => kind <= PartKind.Windows), kind =>
                {
                    var row = new PartRow(kind) { Part = analysis.Find(kind) };
                    PartText.Describe(row);
                    Assert.NotEmpty(row.Sentence);
                });
            }
        }
    }

    [Fact]
    public void AnEnormousFileIsIgnored()
    {
        File.Save(Of(ExamplePc.GamingTower));
        System.IO.File.AppendAllText(Place, new string(' ', 1 << 18));
        Assert.Null(File.Load());
    }

    [Fact]
    public void ErasingLeavesNothing()
    {
        Assert.True(File.Erase());
        File.Save(Of(ExamplePc.GamingTower));
        Assert.True(File.Erase());
        Assert.Empty(_folder.GetFileSystemInfos());
        Assert.True(new AnalysisFile(Path.Combine(_folder.FullName, "nowhere", "components.json")).Erase());
    }

    [Fact]
    public void FiveAnalysesPerMinuteAreAllowed()
    {
        var watch = new SampleWatch();
        var limit = new AnalysisLimit(watch);
        for (var turn = 0; turn < AnalysisLimit.MostPerPeriod; turn++)
        {
            Assert.True(limit.TryStart());
            watch.Advance(TimeSpan.FromSeconds(10));
        }

        Assert.False(limit.TryStart());
        watch.Advance(TimeSpan.FromSeconds(10));
        Assert.True(limit.TryStart());
        Assert.False(limit.TryStart());
    }

    private static ComponentsAnalysis Of(ExamplePc pc) => new(new DateTimeOffset(2026, 3, 14, 15, 42, 0, TimeSpan.FromHours(1)), pc.Parts);
}
