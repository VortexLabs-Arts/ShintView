using System.Diagnostics;
using System.Runtime.Versioning;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.UIA3;
using Microsoft.Win32;
using ShintView.Core.Programs;
using ShintView.Windows.Programs;
using ShintView.Windows.Desktop;

namespace ShintView.Windows.Tests;

[SupportedOSPlatform("windows10.0.17763")]
public sealed class StartupTests : IDisposable
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved";
    private const string Name = "ShintView test entry";

    private static readonly string Link = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.Startup), $"{Name}.lnk");

    private readonly ITestOutputHelper _output;
    private readonly WindowsStartup _startup = new(Path.Combine(Path.GetTempPath(), $"{Name}.json"));

    public StartupTests(ITestOutputHelper output)
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true", "These tests add startup programs.");
        _output = output;
        Clean();
    }

    public void Dispose() => Clean();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheSmallStartingWindowIsDrawn(bool isDark)
    {
        // A mistake in its drawing stops the whole program, this test included.
        using (new StartingWindow("ShintView", isDark))
        {
            RunningApp.WaitFor("the small window", () => RunningApp.StartingWindow == 0 ? null : "seen");
            Thread.Sleep(1000);
            RunningApp.Capture($"petite fenetre {(isDark ? "sombre" : "claire")}");
        }

        RunningApp.WaitFor("the end of the small window", () => RunningApp.StartingWindow == 0 ? "gone" : null);
    }

    [Fact]
    public async Task AnEntryOfTheUserIsTurnedOffAndOnAsInWindows()
    {
        using (var run = Registry.CurrentUser.CreateSubKey(RunKey))
        {
            run.SetValue(Name, $"\"{Places.TestProgram}\" window");
        }

        await ProveAsync($@"me\Run\{Name}");
    }

    [Fact]
    public async Task AShortcutInTheStartupFolderIsTurnedOffAndOnAsInWindows()
    {
        PowerShell.Run($"$link = (New-Object -ComObject WScript.Shell).CreateShortcut('{Link}'); $link.TargetPath = '{Places.TestProgram}'; $link.Arguments = 'window'; $link.Save()");
        await ProveAsync($@"me\StartupFolder\{Name}.lnk");
        Assert.True(File.Exists(Link));
    }

    [Fact]
    public async Task AnEntryOfTheWholePcIsShownButNeverChanged()
    {
        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
            using var run = root.CreateSubKey(RunKey);
            run.SetValue(Name, $"\"{Places.TestProgram}\" window");
        }

        var before = Photograph();
        foreach (var id in new[] { $@"all\Run\{Name}", $@"all\Run32\{Name}" })
        {
            var entry = await ReadAsync(id);
            Assert.True(entry is { IsEnabled: true, IsManagedByWindows: true }, $"{entry}");
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _startup.ChangeAsync(entry, false));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _startup.ChangeAsync(entry with { IsManagedByWindows = false }, false));
            Assert.True((await ReadAsync(id)).IsEnabled);
        }

        Assert.Equal(before, Photograph());
    }

    [Fact]
    public async Task AnAppOfTheStoreIsTurnedOffAndOnAsInWindows()
    {
        var id = (await _startup.FindAsync()).First(entry => entry.Id.StartsWith(@"store\Microsoft.WindowsTerminal_", StringComparison.Ordinal)).Id;
        var wasOn = (await ReadAsync(id)).IsEnabled;
        var others = Others(Photograph());
        try
        {
            foreach (var isOn in new[] { true, false, true })
            {
                await _startup.ChangeAsync(await ReadAsync(id), isOn);
                var entry = await ReadAsync(id);
                Assert.Equal(isOn, entry.IsEnabled);
                Assert.Equal(isOn ? "On" : "Off", StateInSettings(entry.Name));
            }

            Assert.Equal(others, Others(Photograph()));
        }
        finally
        {
            await _startup.ChangeAsync(await ReadAsync(id), wasOn);
        }
    }

    [Fact]
    public async Task TheListIsTheSameAsInTheSettingsOfWindows()
    {
        using (var run = Registry.CurrentUser.CreateSubKey(RunKey))
        {
            run.SetValue(Name, $"\"{Places.TestProgram}\" window");
        }

        _startup.OpenWindowsSettings();
        using var automation = new UIA3Automation();
        string[] ReadToggles() =>
        [
            .. automation.GetDesktop().FindAllDescendants(condition => condition.ByControlType(ControlType.Button).And(condition.ByFrameworkId("XAML")))
                .Where(button => button.Patterns.Toggle.IsSupported && button.ClassName == "ToggleSwitch")
                .Select(button => $"{button.Name} {button.Patterns.Toggle.Pattern.ToggleState.Value}")
                .Order(StringComparer.Ordinal),
        ];
        RunningApp.WaitFor("the startup page of Settings", () => ReadToggles() is { Length: > 0 } ? "open" : null);
        Thread.Sleep(2000);
        var windows = ReadToggles();
        RunningApp.Capture("demarrage liste de Windows");
        var ours = (await _startup.FindAsync()).Select(entry => $"{entry.Name} {(entry.IsEnabled ? "On" : "Off")}").Order(StringComparer.Ordinal).ToArray();
        _output.WriteLine($"Windows:\n{string.Join('\n', windows)}\n\nShintView:\n{string.Join('\n', ours)}");
        Assert.Equal(windows, ours);
    }

    private static string[] Photograph() =>
    [
        .. from root in new[] { Registry.CurrentUser, Registry.LocalMachine }
           from path in new[] { RunKey, $@"{ApprovedKey}\Run", $@"{ApprovedKey}\Run32", $@"{ApprovedKey}\StartupFolder", @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run" }
           from line in Values(root, path)
           select line,
        .. Directory.GetFiles(Environment.GetFolderPath(Environment.SpecialFolder.Startup)),
        .. Directory.GetFiles(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup)),
    ];

    private static IEnumerable<string> Values(RegistryKey root, string path)
    {
        using var key = root.OpenSubKey(path);
        foreach (var name in key?.GetValueNames() ?? [])
        {
            var value = key!.GetValue(name);
            yield return $@"{root.Name}\{path}\{name} = {(value is byte[] bytes ? Convert.ToHexString(bytes) : value)}";
        }
    }

    private async Task ProveAsync(string id)
    {
        var others = Others(Photograph());
        var entry = await ReadAsync(id);
        _output.WriteLine($"{entry}");
        Assert.True(entry is { IsEnabled: true, IsManagedByWindows: false }, $"{entry}");
        Assert.Equal(Places.TestProgram, entry.ProgramId, (first, second) => Path.GetFileName(first) == Path.GetFileName(second));
        Assert.Equal("On", StateInSettings(entry.Name));

        using var alreadyOpen = new TestProgram("window");
        await _startup.ChangeAsync(entry, false);
        Assert.False((await ReadAsync(id)).IsEnabled);
        Assert.Equal("Off", StateInSettings(entry.Name));
        RunningApp.Capture($"demarrage {id.Split('\\')[0]} {id.Split('\\')[1].Split('.')[0]} desactive dans Windows");
        Assert.False(alreadyOpen.Process.HasExited);

        await _startup.ChangeAsync(entry, true);
        Assert.True((await ReadAsync(id)).IsEnabled);
        Assert.Equal("On", StateInSettings(entry.Name));
        Assert.Equal(others, Others(Photograph()));
    }

    private static string[] Others(string[] lines) => [.. lines.Where(line => !line.Contains(Name, StringComparison.Ordinal))];

    private async Task<StartupEntry> ReadAsync(string id)
    {
        var entries = await _startup.FindAsync();
        return entries.SingleOrDefault(entry => entry.Id == id)
            ?? throw new InvalidOperationException($"{id} is not in:\n{string.Join('\n', entries.Select(entry => entry.Id))}");
    }

    private string StateInSettings(string name)
    {
        CloseSettings();
        _startup.OpenWindowsSettings();
        using var automation = new UIA3Automation();
        try
        {
            var toggle = RunningApp.WaitFor($"{name} in Settings", () => automation.GetDesktop()
                .FindFirstDescendant(condition => condition.ByControlType(ControlType.Button).And(condition.ByName(name)).And(condition.ByFrameworkId("XAML"))));
            return $"{toggle.Patterns.Toggle.Pattern.ToggleState.Value}";
        }
        catch (TimeoutException)
        {
            _output.WriteLine(string.Join('\n', automation.GetDesktop().FindAllDescendants()
                .Where(part => part.Properties.Name.ValueOrDefault is { Length: > 0 })
                .Select(part => $"{part.Properties.ControlType.ValueOrDefault} {part.Properties.FrameworkId.ValueOrDefault} {part.Properties.ClassName.ValueOrDefault} {part.Properties.Name.ValueOrDefault}")
                .Take(300)));
            throw;
        }
        finally
        {
            CloseSettings();
        }
    }

    private static void CloseSettings()
    {
        foreach (var settings in Process.GetProcessesByName("SystemSettings"))
        {
            settings.Kill();
            settings.WaitForExit();
            settings.Dispose();
        }
    }

    private void Clean()
    {
        CloseSettings();
        foreach (var kind in new[] { "Run", "StartupFolder" })
        {
            using var approved = Registry.CurrentUser.OpenSubKey($@"{ApprovedKey}\{kind}", writable: true);
            approved?.DeleteValue(Name, throwOnMissingValue: false);
            approved?.DeleteValue($"{Name}.lnk", throwOnMissingValue: false);
        }

        using (var run = Registry.CurrentUser.CreateSubKey(RunKey))
        {
            run.DeleteValue(Name, throwOnMissingValue: false);
        }

        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
            using var run = root.CreateSubKey(RunKey);
            run.DeleteValue(Name, throwOnMissingValue: false);
        }

        File.Delete(Link);
    }
}
