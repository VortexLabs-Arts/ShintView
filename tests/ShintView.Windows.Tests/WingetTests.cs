using System.Diagnostics;
using ShintView.Core.Programs;
using ShintView.Windows.Programs;

namespace ShintView.Windows.Tests;

public sealed class WingetTests(ITestOutputHelper output)
{
    private const string Package = "jqlang.jq";

    [Fact]
    public async Task ARealOldSoftwareIsFoundThenUpdated()
    {
        await RunAsync("install", "--id", Package, "--exact", "--version", "1.7.1", "--source", "winget", "--accept-source-agreements");
        try
        {
            var winget = new Winget();
            var watch = Stopwatch.StartNew();
            var search = await winget.FindAsync();
            output.WriteLine($"{search.Updates.Count} updates, {search.Unreadable} unreadable, {watch.ElapsedMilliseconds} ms");
            Assert.Equal(SoftwareSearchResult.Done, search.Result);
            var update = Assert.Single(search.Updates, update => update.Id == Package);
            Assert.Equal("1.7.1", update.Version);

            Assert.Equal(SoftwareOutcome.NotPossible, await winget.InstallAsync(update with { NewVersion = "0.0.1" }));
            Assert.Equal(SoftwareOutcome.Updated, await winget.InstallAsync(update));
            Assert.DoesNotContain((await winget.FindAsync()).Updates, other => other.Id == Package);
        }
        finally
        {
            await RunAsync("uninstall", "--id", Package, "--exact");
        }
    }

    [Fact]
    public async Task AMissingWingetIsSaid() =>
        Assert.Equal(SoftwareSearchResult.NoTool, (await new Winget(@"C:\Nothing\winget.exe").FindAsync()).Result);

    private async Task RunAsync(params string[] arguments)
    {
        using var process = Process.Start(new ProcessStartInfo("winget", [.. arguments, "--disable-interactivity"]) { RedirectStandardOutput = true })!;
        output.WriteLine(await process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken));
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        output.WriteLine($"winget {arguments[0]}: 0x{process.ExitCode:X8}");
    }
}
