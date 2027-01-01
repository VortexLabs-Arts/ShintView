using System.Diagnostics;
using ShintView.Core.Measures;
using ShintView.Windows.Programs;

namespace ShintView.Windows.Tests;

public sealed class ProgramTests(ITestOutputHelper output)
{
    private readonly ProgramReader _reader = new();

    [Fact]
    public async Task AProgramClosesNormally()
    {
        using var program = new TestProgram("window");
        program.WaitForWindow();
        _reader.Read();
        Assert.True(await new ProgramCloser(_reader).CloseAsync(TestProgram.Location, TestContext.Current.CancellationToken));
        Assert.True(program.Process.HasExited);
        Assert.Equal(0, program.Process.ExitCode);
    }

    [Fact]
    public async Task AStubbornProgramIsOnlyStoppedWhenForced()
    {
        using var program = new TestProgram("stubborn");
        program.WaitForWindow();
        _reader.Read();
        var closer = new ProgramCloser(_reader, TimeSpan.FromSeconds(2));
        Assert.False(await closer.CloseAsync(TestProgram.Location, TestContext.Current.CancellationToken));
        Assert.False(program.Process.HasExited);
        Assert.True(await closer.ForceCloseAsync(TestProgram.Location, TestContext.Current.CancellationToken));
        Assert.True(program.Process.HasExited);
    }

    [Fact]
    public async Task ForcingLeavesAloneWhatWasOpenedAfterTheQuestion()
    {
        using var first = new TestProgram("stubborn");
        first.WaitForWindow();
        _reader.Read();
        var closer = new ProgramCloser(_reader, TimeSpan.FromSeconds(2));
        Assert.False(await closer.ForceCloseAsync(TestProgram.Location, TestContext.Current.CancellationToken));
        Assert.False(first.Process.HasExited);
        Assert.False(await closer.CloseAsync(TestProgram.Location, TestContext.Current.CancellationToken));

        using var second = new TestProgram("stubborn");
        second.WaitForWindow();
        _reader.Read();
        Assert.True(await closer.ForceCloseAsync(TestProgram.Location, TestContext.Current.CancellationToken));
        Assert.True(first.Process.HasExited);
        Assert.False(second.Process.HasExited);
    }

    [Fact]
    public async Task VitalProgramsAreLockedAndRefused()
    {
        var programs = _reader.Read();
        foreach (var program in programs.OrderBy(program => program.Lock))
        {
            output.WriteLine($"{program.Lock,-10} {program.Name} ({program.Processes.Count}) {program.Id}");
        }

        foreach (var name in (string[])["csrss", "wininit", "winlogon", "services", "lsass", "svchost", "System", "dwm"])
        {
            var vital = programs.Where(program => program.Processes.Any(process =>
                Path.GetFileNameWithoutExtension(process.Name).Equals(name, StringComparison.OrdinalIgnoreCase))).ToArray();
            Assert.NotEmpty(vital);
            Assert.All(vital, program => Assert.Equal(ProgramLock.Windows, program.Lock));
        }

        var host = programs.First(program => program.Id.EndsWith("svchost.exe", StringComparison.OrdinalIgnoreCase));
        var before = Process.GetProcessesByName("svchost").Select(process => process.Id).ToHashSet();
        var closer = new ProgramCloser(_reader, TimeSpan.FromSeconds(1));
        await closer.CloseAsync(host.Id, TestContext.Current.CancellationToken);
        await closer.ForceCloseAsync(host.Id, TestContext.Current.CancellationToken);
        var after = Process.GetProcessesByName("svchost").Select(process => process.Id).ToHashSet();
        Assert.True(before.Intersect(after).Count() >= before.Count - 2);
    }

    [Fact]
    public void ShintViewDoesNotOfferToCloseItself() => Assert.Equal(
        ProgramLock.ShintView,
        _reader.Read().Single(program => program.Id.Equals(Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)).Lock);

    [Theory]
    [InlineData(@"C:\Windows\System32\svchost.exe", true)]
    [InlineData(@"C:\WINDOWS\explorer.exe", true)]
    [InlineData(@"C:\Windows\System32\notepad.exe", false)]
    [InlineData(@"C:\WindowsApps\game.exe", false)]
    [InlineData(@"C:\ProgramData\Microsoft\Windows Defender\Platform\4.18\MsMpEng.exe", true)]
    [InlineData(@"C:\Program Files\Mozilla Firefox\firefox.exe", false)]
    public void OnlyWindowsToolsMadeForPeopleCanBeClosed(string path, bool isLocked) =>
        Assert.Equal(isLocked, ProcessIdentity.IsPartOfWindows(path));

    [Fact]
    public void ARealIconIsRead()
    {
        var icon = new ProgramIcons().Load(Path.Combine(Environment.SystemDirectory, "notepad.exe"));
        Assert.NotNull(icon);
        Assert.Equal(icon.Width * icon.Height * 4, icon.Bgra.Length);
        Assert.Contains(icon.Bgra.Where((_, index) => index % 4 == 3), alpha => alpha > 0);
        Assert.Null(new ProgramIcons().Load("System"));
    }
}
