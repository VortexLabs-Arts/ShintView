using System.Runtime.Versioning;
using ShintView.Core.Programs;
using ShintView.Core.Services;
using ShintView.Windows.Programs;

namespace ShintView.Windows.Tests;

[SupportedOSPlatform("windows10.0.17763")]
public sealed class AddedStartupTests : IDisposable
{
    private readonly ITestOutputHelper _output;
    private readonly StartMenu _menu = new();
    private readonly WindowsStartup _startup = new(Path.Combine(StartMenu.Folder, "added.json"));

    public AddedStartupTests(ITestOutputHelper output)
    {
        _output = output;
        Directory.CreateDirectory(StartMenu.Folder);
    }

    public void Dispose() => _menu.Dispose();

    [Fact]
    public async Task AnApplicationIsAddedTurnedOffTurnedOnAndRemoved()
    {
        StartMenu.Write(StartMenu.Mine, Places.TestProgram);
        StartMenu.Write(StartMenu.OfEveryone, Places.TestProgram);
        var offered = await _startup.FindApplicationsAsync();
        _output.WriteLine(string.Join('\n', offered));
        var application = Assert.Single(offered, app => app.Name == StartMenu.Name);
        Assert.False(application.NeedsAdministrator);

        await _startup.AddAsync(application);
        var entry = await ReadAsync(StartMenu.Added);
        Assert.True(entry is { IsEnabled: true, IsAddedByShintView: true, IsManagedByWindows: false }, $"{entry}");
        Assert.Equal(application.ProgramId, entry.ProgramId);
        Assert.Equal(await BytesOf(application.Shortcut), await BytesOf(StartMenu.Added));
        Assert.DoesNotContain(await _startup.FindApplicationsAsync(), app => app.Name == StartMenu.Name);

        await _startup.ChangeAsync(entry, false);
        entry = await ReadAsync(StartMenu.Added);
        Assert.True(entry is { IsEnabled: false, IsAddedByShintView: true }, $"{entry}");
        await _startup.ChangeAsync(entry, true);
        entry = await ReadAsync(StartMenu.Added);
        Assert.True(entry is { IsEnabled: true, IsAddedByShintView: true }, $"{entry}");

        Assert.Equal(RecycleResult.Done, await _startup.RemoveAsync(entry));
        Assert.DoesNotContain(await _startup.FindAsync(), other => other.Id == entry.Id);
        Assert.True(File.Exists(StartMenu.InBin(StartMenu.Added)));
        Assert.True(File.Exists(Places.TestProgram));
        Assert.True(File.Exists(StartMenu.Mine));
        _menu.CheckNothingIsLeft();
    }

    [Fact]
    public async Task AFileWithTheSameNameIsNeverReplaced()
    {
        StartMenu.Write(StartMenu.Added, @"C:\Windows\notepad.exe", "");
        StartMenu.TurnOff(StartMenu.Added);
        StartMenu.TurnOff(StartMenu.AddedBeside);
        var before = await BytesOf(StartMenu.Added);
        await _startup.AddAsync(await OfferAsync());
        Assert.Equal(before, await BytesOf(StartMenu.Added));
        Assert.True(await ReadAsync(StartMenu.Added) is { IsEnabled: false, IsAddedByShintView: false });
        Assert.True(await ReadAsync(StartMenu.AddedBeside) is { IsEnabled: true, IsAddedByShintView: true });
    }

    [Fact]
    public async Task AnOldDisabledSettingDoesNotTurnTheApplicationOff()
    {
        StartMenu.TurnOff(StartMenu.Added);
        await _startup.AddAsync(await OfferAsync());
        Assert.True((await ReadAsync(StartMenu.Added)).IsEnabled);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AnApplicationThatNeedsAnAdministratorIsRefused(bool isInTheShortcut)
    {
        var program = Places.TestProgram;
        if (!isInTheShortcut)
        {
            program = Path.Combine(StartMenu.Folder, "registry.exe");
            File.Copy(@"C:\Windows\regedit.exe", program);
        }

        StartMenu.Write(StartMenu.Mine, program);
        if (isInTheShortcut)
        {
            var link = await BytesOf(StartMenu.Mine);
            link[0x15] |= 0x20;
            await File.WriteAllBytesAsync(StartMenu.Mine, link, TestContext.Current.CancellationToken);
        }

        var application = Assert.Single(await _startup.FindApplicationsAsync(), app => app.Name == StartMenu.Name);
        Assert.True(application.NeedsAdministrator);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _startup.AddAsync(application));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _startup.AddAsync(application with { NeedsAdministrator = false }));
        _menu.CheckNothingIsLeft();
    }

    [Fact]
    public async Task AnApplicationThatIsGoneIsNotAdded()
    {
        var application = await OfferAsync();
        File.Delete(StartMenu.Mine);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _startup.AddAsync(application));
        _menu.CheckNothingIsLeft();
    }

    [Fact]
    public async Task AShortcutChangedBySomeoneElseIsKept()
    {
        await _startup.AddAsync(await OfferAsync());
        var entry = await ReadAsync(StartMenu.Added);
        StartMenu.Write(StartMenu.Added, Places.TestProgram, "window other");
        var changed = await BytesOf(StartMenu.Added);
        Assert.False((await ReadAsync(StartMenu.Added)).IsAddedByShintView);
        Assert.Equal(RecycleResult.Changed, await _startup.RemoveAsync(entry));
        Assert.Equal(changed, await BytesOf(StartMenu.Added));
        Assert.Null(StartMenu.InBin(StartMenu.Added));
    }

    [Fact]
    public async Task AShortcutThatShintViewDidNotCreateIsKept()
    {
        StartMenu.Write(StartMenu.Added, Places.TestProgram);
        var entry = await ReadAsync(StartMenu.Added);
        Assert.False(entry.IsAddedByShintView);
        Assert.Equal(RecycleResult.Changed, await _startup.RemoveAsync(entry with { IsAddedByShintView = true }));
        Assert.True(File.Exists(StartMenu.Added));
    }

    private static Task<byte[]> BytesOf(string file) => File.ReadAllBytesAsync(file, TestContext.Current.CancellationToken);

    private async Task<StartupApplication> OfferAsync()
    {
        StartMenu.Write(StartMenu.Mine, Places.TestProgram);
        return Assert.Single(await _startup.FindApplicationsAsync(), app => app.Name == StartMenu.Name);
    }

    private async Task<StartupEntry> ReadAsync(string shortcut) =>
        Assert.Single(await _startup.FindAsync(), entry => entry.Id == $@"me\StartupFolder\{Path.GetFileName(shortcut)}");
}
