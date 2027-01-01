using System.Diagnostics;
using System.Runtime.Versioning;
using Microsoft.Win32;
using ShintView.Core.Past;
using ShintView.Windows.Programs;

namespace ShintView.Windows.Tests;

[SupportedOSPlatform("windows10.0.17763")]
public sealed class PastTests(ITestOutputHelper output)
{
    private const string Uninstall = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\ShintViewPastTest";
    private const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";

    [Fact]
    public async Task ARealInstallationUpdateAndRemovalAreNoticed()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"shintview-{Guid.NewGuid():N}");
        var inventory = new WindowsInventory(new WindowsStartup(Path.Combine(folder, "added.json")));
        var file = new PastFile<ChangeMemory>(Path.Combine(folder, "changes.json"), PastJson.Default.ChangeMemory);
        try
        {
            var memory = await LookAsync(null);
            output.WriteLine($"{memory.Seen.Applications!.Count} applications, {memory.Seen.Drivers!.Count} drivers, {memory.Seen.Startup!.Count} startup programs");
            Assert.NotEmpty(memory.Seen.Applications);

            Declare("1.0");
            Registry.CurrentUser.CreateSubKey(Run).SetValue("ShintViewPastTest", @"C:\Nothing\ShintView past test.exe");
            memory = await LookAsync(memory);
            Assert.Equal(
                [(ChangeKind.Application, ChangeAction.Added), (ChangeKind.Startup, ChangeAction.Added)],
                Ours(memory).Select(change => (change.Kind, change.Action)).Order());

            Declare("2.0");
            memory = await LookAsync(memory);
            var update = Assert.Single(Ours(memory), change => change.Action == ChangeAction.Updated);
            Assert.Equal(("1.0", "2.0"), (update.OldVersion, update.NewVersion));

            Registry.CurrentUser.DeleteSubKey(Uninstall);
            memory = await LookAsync(memory);
            Assert.Single(Ours(memory), change => change.Action == ChangeAction.Removed);
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKey(Uninstall, throwOnMissingSubKey: false);
            Registry.CurrentUser.CreateSubKey(Run).DeleteValue("ShintViewPastTest", throwOnMissingValue: false);
        }

        async Task<ChangeMemory> LookAsync(ChangeMemory? past)
        {
            var watch = Stopwatch.StartNew();
            var memory = ChangeFinder.Look(past, await inventory.ReadAsync(), [], DateTime.Now);
            Assert.True(file.Save(memory));
            output.WriteLine($"One look: {watch.ElapsedMilliseconds} ms");
            return file.Load()!;
        }
    }

    [Fact]
    public async Task TheUpdatesOfWindowsComeFromItsOwnHistory()
    {
        var inventory = new WindowsInventory(new WindowsStartup(Path.Combine(Path.GetTempPath(), "nothing.json")));
        var watch = Stopwatch.StartNew();
        var updates = await inventory.FindUpdatesAsync(DateTime.Now.AddDays(-400));
        output.WriteLine($"{updates.Count} updates in {watch.ElapsedMilliseconds} ms");
        Assert.All(updates, update =>
        {
            output.WriteLine($"{update.Time:g} {update.Name}");
            Assert.InRange(update.Time, DateTime.Now.AddDays(-400), DateTime.Now);
            Assert.DoesNotContain("2267602", update.Name, StringComparison.Ordinal);
        });
    }

    private static IEnumerable<PcChange> Ours(ChangeMemory memory) =>
        memory.Changes.Where(change => change.Name.Contains("past test", StringComparison.OrdinalIgnoreCase) || change.Name == "ShintViewPastTest");

    private static void Declare(string version)
    {
        using var key = Registry.CurrentUser.CreateSubKey(Uninstall);
        key.SetValue("DisplayName", "ShintView past test");
        key.SetValue("DisplayVersion", version);
        key.SetValue("UninstallString", $"\"{TestProgram.Location}\" window");
    }
}
