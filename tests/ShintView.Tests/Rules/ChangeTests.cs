using ShintView.Core.Past;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Rules;

public sealed class ChangeTests
{
    private static readonly DateTime Now = SamplePast.Now;
    private static readonly PcInventory Before = new([new("Firefox", "135.0"), new("Discord", "1.0")], [new("Audio", "1.0")], [new("Steam")]);

    [Fact]
    public void TheFirstLookOnlyKeepsWhatWindowsDates()
    {
        var old = new InstalledItem("Old", "1", DateOnly.FromDateTime(Now.AddDays(-200)));
        var recent = new InstalledItem("Recent", "2", DateOnly.FromDateTime(Now.AddDays(-5)));
        var impossible = new InstalledItem("Future", "3", DateOnly.FromDateTime(Now.AddDays(5)));
        var update = new PcChange(Now.AddDays(-10), ChangeKind.WindowsUpdate, ChangeAction.Added, "KB1");
        var memory = ChangeFinder.Look(null, Before with { Applications = [old, recent, impossible, new("Undated")] }, [update], Now);

        Assert.Equal(["Recent", "KB1"], memory.Changes.Select(change => change.Name));
        Assert.Equal((ChangeAction.AddedOrUpdated, true), (memory.Changes[0].Action, memory.Changes[0].IsDayOnly));
    }

    [Fact]
    public void ApplicationsInstalledUpdatedAndRemovedAreToldApart()
    {
        var changes = Compare(Before with { Applications = [new("Firefox", "136.0"), new("OBS", "31")] });
        Assert.Equal(
            [("Discord", ChangeAction.Removed, "1.0", null), ("Firefox", ChangeAction.Updated, "135.0", "136.0"), ("OBS", ChangeAction.Added, null, "31")],
            changes.OrderBy(change => change.Name, StringComparer.Ordinal).Select(change => (change.Name, change.Action, change.OldVersion, change.NewVersion)));
        Assert.All(changes, change => Assert.Equal(ChangeKind.Application, change.Kind));
    }

    [Fact]
    public void AVersionWrittenInTheNameIsAnUpdateAndTwoVersionsSideBySideAreNot()
    {
        var python = Before with { Applications = [new("Python 3.13.0 (64-bit)", "3.13.0")] };
        var updated = Assert.Single(Compare(python with { Applications = [new("Python 3.13.1 (64-bit)", "3.13.1")] }, python));
        Assert.Equal(("Python 3.13.1 (64-bit)", ChangeAction.Updated), (updated.Name, updated.Action));

        var added = Assert.Single(Compare(python with { Applications = [.. python.Applications!, new("Python 3.14.0 (64-bit)", "3.14.0")] }, python));
        Assert.Equal(("Python 3.14.0 (64-bit)", ChangeAction.Added), (added.Name, added.Action));
    }

    [Fact]
    public void AListThatWasNotReadNeverLooksLikeRemovals()
    {
        var first = ChangeFinder.Look(null, Before, [], Now.AddHours(-1));
        var blind = ChangeFinder.Look(first, new PcInventory(null, null, null), [], Now);
        Assert.Empty(blind.Changes);
        Assert.Empty(ChangeFinder.Look(blind, Before with { Applications = [] }, [], Now).Changes);
        Assert.Equal("Discord", Assert.Single(ChangeFinder.Look(blind, Before with { Applications = [Before.Applications![0]] }, [], Now).Changes).Name);
    }

    [Fact]
    public void APartReadForTheFirstTimeIsNotAChange()
    {
        var first = ChangeFinder.Look(null, Before with { Drivers = null, Startup = null }, [], Now.AddHours(-1));
        Assert.Empty(ChangeFinder.Look(first, Before, [], Now).Changes);
    }

    [Fact]
    public void OnlyWhatIsAddedToTheStartupIsTold()
    {
        var change = Assert.Single(Compare(Before with { Startup = [new("Discord")] }));
        Assert.Equal((ChangeKind.Startup, "Discord"), (change.Kind, change.Name));
    }

    [Fact]
    public void AfterDaysWithoutShintViewTheDateStaysHonest()
    {
        var last = Now.AddDays(-4);
        var changes = Compare(
            Before with
            {
                Applications = [.. Before.Applications!, new("Dated", "1", DateOnly.FromDateTime(Now.AddDays(-2))), new("Undated", "1")],
            },
            last: last);
        var dated = changes.Single(change => change.Name == "Dated");
        Assert.Equal((Now.Date.AddDays(-2), true), (dated.Time, dated.IsDayOnly));
        var undated = changes.Single(change => change.Name == "Undated");
        Assert.Equal((Now, last), (undated.Time, undated.NotBefore));
    }

    [Fact]
    public void TheHistoryIsLimitedInTimeAndNeverRepeatsAnUpdate()
    {
        var update = new PcChange(Now.AddDays(-89), ChangeKind.WindowsUpdate, ChangeAction.Added, "KB1");
        var memory = ChangeFinder.Look(null, Before, [update], Now);
        memory = ChangeFinder.Look(memory, Before, [update], Now.AddHours(1));
        Assert.Single(memory.Changes);
        Assert.Empty(ChangeFinder.Look(memory, Before, [], Now.AddDays(3)).Changes);
    }

    [Fact]
    public void WhatWasErasedNeverComesBack()
    {
        var update = new PcChange(Now.AddDays(-1), ChangeKind.WindowsUpdate, ChangeAction.Added, "KB1");
        var erased = ChangeFinder.Erase(ChangeFinder.Look(null, Before, [update], Now), Now);
        Assert.Empty(erased.Changes);
        var next = ChangeFinder.Look(erased, Before with { Startup = [new("Steam"), new("Discord")] }, [update], Now.AddMinutes(30));
        Assert.Equal("Discord", Assert.Single(next.Changes).Name);
    }

    [Fact]
    public void OnlyWhatSurelyHappenedJustBeforeIsLinkedToASlowdown()
    {
        PcChange At(string name, double hours) => new(Now.AddHours(hours), ChangeKind.Application, ChangeAction.Updated, name);
        PcChange Day(string name, int days) => new(Now.Date.AddDays(days), ChangeKind.Application, ChangeAction.AddedOrUpdated, name) { IsDayOnly = true };
        var changes = new[]
        {
            At("After", 1), At("Just before", -1), At("Long before", -30), At("Somewhere", -1) with { NotBefore = Now.AddDays(-6) },
            Day("Same day", 0), Day("Day before", -1), Day("Two days before", -2),
        };
        Assert.Equal(["Just before", "Day before"], ChangeFinder.JustBefore(changes, Now).Select(change => change.Name));
    }

    [Fact]
    public void TheFileKeepsEverythingAndABrokenOneIsForgotten()
    {
        var path = Path.Combine(Path.GetTempPath(), $"shintview-{Guid.NewGuid():N}", "changes.json");
        var file = new PastFile<ChangeMemory>(path, PastJson.Default.ChangeMemory);
        Assert.Null(file.Load());
        Assert.True(file.Save(ChangeFinder.Erase(SamplePast.Memory, Now) with { Changes = SamplePast.Memory.Changes }));
        var loaded = file.Load()!;
        Assert.Equal(SamplePast.Memory.Changes, loaded.Changes);
        Assert.Equal(SamplePast.Memory.Seen.Applications!, loaded.Seen.Applications!);
        Assert.Equal((SamplePast.Memory.SeenAt, Now), (loaded.SeenAt, loaded.ErasedAt));

        File.WriteAllText(path, """{"Seen":null,"SeenAt":"2026-03-02T00:00:00","Changes":[]}""");
        Assert.Null(file.Load());
        File.WriteAllText(path, "{ broken");
        Assert.Null(file.Load());
    }

    private static IReadOnlyList<PcChange> Compare(PcInventory now, PcInventory? before = null, DateTime? last = null) =>
        ChangeFinder.Look(ChangeFinder.Look(null, before ?? Before, [], last ?? Now.AddHours(-1)), now, [], Now).Changes;
}
