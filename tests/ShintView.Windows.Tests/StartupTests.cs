using System.Diagnostics;
using System.Runtime.Versioning;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.UIA3;
using Microsoft.Win32;
using ShintView.Core.Programs;
using ShintView.Windows.Programs;

namespace ShintView.Windows.Tests;

[SupportedOSPlatform("windows10.0.17763")]
public sealed class StartupTests : IDisposable
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved";
    private const string Name = "ShintView test entry";
    private const string PackageName = "ShintView.StartupTest";
    private const string TaskName = "ShintViewTestTask";

    private static readonly string Link = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.Startup), $"{Name}.lnk");

    private readonly ITestOutputHelper _output;
    private readonly WindowsStartup _startup = new();
    private readonly string _package = Path.Combine(Path.GetTempPath(), PackageName);

    public StartupTests(ITestOutputHelper output)
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true", "These tests add startup programs.");
        _output = output;
        Clean();
    }

    public void Dispose() => Clean();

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
        PowerShell.Run(@"New-Item 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock' -Force | Out-Null; Set-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock' AllowDevelopmentWithoutDevLicense 1 -Type DWord");
        Directory.CreateDirectory(_package);
        foreach (var file in Directory.GetFiles(Path.GetDirectoryName(Places.TestProgram)!))
        {
            File.Copy(file, Path.Combine(_package, Path.GetFileName(file)), overwrite: true);
        }

        File.WriteAllBytes(Path.Combine(_package, "logo.png"), Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg=="));
        File.WriteAllText(Path.Combine(_package, "AppxManifest.xml"), $"""
            <?xml version="1.0" encoding="utf-8"?>
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10"
                     xmlns:uap="http://schemas.microsoft.com/appx/manifest/uap/windows10"
                     xmlns:desktop="http://schemas.microsoft.com/appx/manifest/desktop/windows10"
                     xmlns:rescap="http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities"
                     IgnorableNamespaces="uap desktop rescap">
              <Identity Name="{PackageName}" Publisher="CN=ShintView" Version="1.0.0.0" ProcessorArchitecture="x64" />
              <Properties>
                <DisplayName>{Name}</DisplayName>
                <PublisherDisplayName>ShintView tests</PublisherDisplayName>
                <Logo>logo.png</Logo>
              </Properties>
              <Dependencies>
                <TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.17763.0" MaxVersionTested="10.0.26100.0" />
              </Dependencies>
              <Resources><Resource Language="en-us" /></Resources>
              <Applications>
                <Application Id="App" Executable="ShintView.TestProgram.exe" EntryPoint="Windows.FullTrustApplication">
                  <uap:VisualElements DisplayName="{Name}" Description="Test" BackgroundColor="transparent" Square150x150Logo="logo.png" Square44x44Logo="logo.png" />
                  <Extensions>
                    <desktop:Extension Category="windows.startupTask" Executable="ShintView.TestProgram.exe" EntryPoint="Windows.FullTrustApplication">
                      <desktop:StartupTask TaskId="{TaskName}" Enabled="true" DisplayName="{Name}" />
                    </desktop:Extension>
                  </Extensions>
                </Application>
              </Applications>
              <Capabilities><rescap:Capability Name="runFullTrust" /></Capabilities>
            </Package>
            """);
        _output.WriteLine(PowerShell.Run($"Add-AppxPackage -Register '{Path.Combine(_package, "AppxManifest.xml")}' 2>&1 | Out-String; Get-AppxPackage {PackageName} | Out-String"));
        var family = PowerShell.Run($"(Get-AppxPackage {PackageName}).PackageFamilyName");
        _output.WriteLine(PowerShell.Run($@"Get-ChildItem 'HKCU:\Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\SystemAppData\{family}' -Recurse | Out-String"));
        await ProveAsync($@"store\{family}\{TaskName}");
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
        PowerShell.Run($"Get-AppxPackage {PackageName} | Remove-AppxPackage");
        if (Directory.Exists(_package))
        {
            Directory.Delete(_package, recursive: true);
        }
    }
}
