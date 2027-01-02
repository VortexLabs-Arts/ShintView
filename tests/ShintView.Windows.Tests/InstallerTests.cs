using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text.Json;
using System.Text.Json.Nodes;
using FlaUI.Core.Definitions;
using Microsoft.Win32;
using ShintView.Windows.Desktop;
using ShintView.Windows.Programs;

namespace ShintView.Windows.Tests;

[SupportedOSPlatform("windows10.0.17763")]
public sealed partial class InstallerTests(ITestOutputHelper output)
{
    private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\ShintView";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    private static readonly string Installed = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ShintView");

    private static readonly string App = Path.Combine(Installed, "current", "ShintView.exe");

    private static readonly string[] Shortcuts =
    [
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "ShintView.lnk"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "ShintView.lnk"),
    ];

    [Fact]
    public void ShintViewIsInstalledUsedUpdatedAndRemovedWithoutATrace()
    {
        var installer = Environment.GetEnvironmentVariable("SHINTVIEW_INSTALLER");
        var next = Environment.GetEnvironmentVariable("SHINTVIEW_NEXT");
        Assert.SkipWhen(installer is null || next is null, "The installer is only built by the installer job.");
        var before = Traces();
        output.WriteLine($"Left there by the build: {string.Join(", ", before)}");

        var watch = Stopwatch.StartNew();
        Run(installer!, "--silent");
        output.WriteLine($"Installed in {watch.Elapsed.TotalSeconds:0.0} s, {SizeOf(Installed) / 1e6:0} MB");
        Assert.All(Shortcuts, shortcut => Assert.True(File.Exists(shortcut), shortcut));
        var version = Version();
        output.WriteLine($"Version {version}");
        output.WriteLine($"{FileVersionInfo.GetVersionInfo(Path.Combine(Installed, "Update.exe"))}");
        foreach (var process in Process.GetProcessesByName("ShintView"))
        {
            process.Kill();
            process.WaitForExit();
        }

        watch.Restart();
        Run(App, "--veloapp-install", version);
        output.WriteLine($"Answered the installer in {watch.ElapsedMilliseconds} ms, {Directory.GetFiles(Path.GetDirectoryName(App)!).Length} files");
        using (var app = new RunningApp(Process.Start(App)))
        {
            app.SkipWelcome();
            RunningApp.Capture("1 installee");
            app.Click("Components", ControlType.ListItem);
            app.Find("Analyze my components", ControlType.Button).Click();
            app.Find("Analyze again", ControlType.Button);
            Assert.True(File.Exists(Path.Combine(Places.Settings, "components.json")));
            app.Click("Settings");
            app.Click("Start with Windows", ControlType.CheckBox);
            app.Click("About");
            app.Find($"Version {version}");
            RunningApp.Capture("2 a propos");
            Thread.Sleep(1000);
            app.Quit();
        }

        Assert.Equal($"\"{App}\" --background", Registry.CurrentUser.OpenSubKey(RunKey)?.GetValue("ShintView"));
        Run(Places.TestProgram, "update", Installed, version, next!);
        Assert.Equal("9.9.9", File.ReadAllText(Path.Combine(next!, "found.txt")));
        using (var updated = new RunningApp(RunningApp.WaitFor(
            "the new version", () => Version() == "9.9.9" ? Process.GetProcessesByName("ShintView").FirstOrDefault() : null, seconds: 60)))
        {
            updated.Find("Home");
            Assert.False(updated.Shows("Choose your language"));
            updated.Click("Components", ControlType.ListItem);
            updated.Find("Analyze again", ControlType.Button);
            updated.Click("Settings");
            updated.Click("About");
            updated.Find("Version 9.9.9");
            RunningApp.Capture("3 mise a jour");

            var command = (string)Registry.CurrentUser.OpenSubKey(UninstallKey)!.GetValue("QuietUninstallString")!;
            output.WriteLine($"Removed by {command}");
            var (file, arguments) = InstalledPrograms.Split(command)!.Value;
            using var removal = Process.Start(new ProcessStartInfo(file, arguments) { UseShellExecute = true })!;
            Assert.True(removal.WaitForExit(TimeSpan.FromMinutes(1)), "The removal never ended");
            Assert.Equal(0, removal.ExitCode);
        }

        RunningApp.WaitFor("the end of the removal", () => Directory.Exists(Installed) ? null : "removed", seconds: 30);
        output.WriteLine("Nothing left in " + Installed);
        Assert.False(Directory.Exists(Places.Settings));
        RunningApp.Capture("4 desinstallee");
        var left = Traces().Except(before).ToArray();
        foreach (var file in left.Where(Directory.Exists).SelectMany(folder => Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)))
        {
            output.WriteLine($"Left behind: {file}");
        }

        Assert.Empty(left);
    }

    [Theory]
    [InlineData("0.1.0-beta.1", "No, never connect to the internet")]
    [InlineData("0.2.0-beta.1", "No, don't look for them")]
    public void APublishedVersionUpdatesToThisOneAndKeepsTheSettings(string published, string noUpdates)
    {
        var installer = Environment.GetEnvironmentVariable("SHINTVIEW_INSTALLER");
        var old = Environment.GetEnvironmentVariable("SHINTVIEW_OLD");
        Assert.SkipWhen(installer is null || old is null, "The installer is only built by the installer job.");
        var release = Path.GetDirectoryName(installer)!;
        using var description = JsonDocument.Parse(File.ReadAllText(Path.Combine(release, "shint.json")));
        var version = description.RootElement.GetProperty("version").GetString()!;
        var settings = Path.Combine(Places.Settings, "settings.json");

        Run(Path.Combine(old!, published, "ShintView-Setup.exe"), "--silent");
        Assert.Equal(published, Version());
        foreach (var process in Process.GetProcessesByName("ShintView"))
        {
            process.Kill();
            process.WaitForExit();
        }

        using (var app = new RunningApp(Process.Start(App)))
        {
            app.SkipWelcome(noUpdates);
            app.Click("Settings");
            app.Click("Start with Windows", ControlType.CheckBox);
            Thread.Sleep(1000);
            app.Quit();
        }

        var changed = JsonNode.Parse(File.ReadAllText(settings))!.AsObject();
        changed["volume"] = 37;
        File.WriteAllText(settings, changed.ToJsonString());
        output.WriteLine(changed.ToJsonString());

        Run(Places.TestProgram, "update", Installed, published, release);
        Assert.Equal(version, File.ReadAllText(Path.Combine(release, "found.txt")));
        using (var updated = new RunningApp(RunningApp.WaitFor(
            "the new version", () => Version() == version ? Process.GetProcessesByName("ShintView").FirstOrDefault() : null, seconds: 60)))
        {
            updated.Find("History", ControlType.ListItem);
            Assert.False(updated.Shows("Choose your language"));
            updated.Click("Settings");
            RunningApp.Capture($"5 mise a jour depuis la {published}");
            updated.Click("Show the widget", ControlType.CheckBox);
            Thread.Sleep(1000);
            updated.Quit();
        }

        var kept = JsonNode.Parse(File.ReadAllText(settings))!.AsObject();
        output.WriteLine(kept.ToJsonString());
        Assert.NotEqual(changed["showsWidget"]?.ToJsonString(), kept["showsWidget"]?.ToJsonString());
        changed.Remove("showsWidget");
        AssertKept(changed, kept, "settings");
        Assert.Equal($"\"{App}\" --background", Registry.CurrentUser.OpenSubKey(RunKey)?.GetValue("ShintView"));
        Remove();
        Assert.False(Directory.Exists(Places.Settings));
    }

    [Fact]
    public void TheInstallerShowsItsPictureThenTheFirstLaunch()
    {
        var installer = Environment.GetEnvironmentVariable("SHINTVIEW_INSTALLER");
        Assert.SkipWhen(installer is null, "The installer is only built by the installer job.");
        var watch = Stopwatch.StartNew();
        using var setup = Process.Start(installer!);
        RunningApp.WaitFor("the picture of the installer", () =>
        {
            setup.Refresh();
            return setup.MainWindowHandle == 0 ? null : "seen";
        });
        output.WriteLine($"Picture after {watch.ElapsedMilliseconds} ms");
        RunningApp.Capture("0 installation");
        using (var app = new RunningApp(RunningApp.WaitFor("ShintView", () => setup.HasExited ? Process.GetProcessesByName("ShintView").FirstOrDefault() : null, seconds: 60)))
        {
            app.Find("Choose your language");
            output.WriteLine($"Installed and open after {watch.Elapsed.TotalSeconds:0.0} s");
            Assert.Equal(0, setup.ExitCode);
            RunningApp.Capture("0 premier lancement");
        }

        Remove();
    }

    /// <summary>A new version may add settings, but each old one keeps its value.</summary>
    private static void AssertKept(JsonNode? before, JsonNode? after, string name)
    {
        if (before is JsonObject group)
        {
            Assert.All(group, one => AssertKept(one.Value, Assert.IsType<JsonObject>(after)[one.Key], $"{name}.{one.Key}"));
        }
        else
        {
            Assert.True(JsonNode.DeepEquals(before, after), name);
        }
    }

    private static void Remove()
    {
        var (file, arguments) = InstalledPrograms.Split((string)Registry.CurrentUser.OpenSubKey(UninstallKey)!.GetValue("QuietUninstallString")!)!.Value;
        using var removal = Process.Start(new ProcessStartInfo(file, arguments) { UseShellExecute = true })!;
        Assert.True(removal.WaitForExit(TimeSpan.FromMinutes(1)), "The removal never ended");
        RunningApp.WaitFor("the end of the removal", () => Directory.Exists(Installed) ? null : "removed", seconds: 30);
    }

    [Fact]
    public void TheLogsOfOtherProgramsStay()
    {
        var logs = Directory.CreateTempSubdirectory("logs-");
        foreach (var name in new[] { "velopack.log", "velopack_ShintView.log", "velopack_Other.log" })
        {
            File.WriteAllText(Path.Combine(logs.FullName, name), "made by the test");
        }

        WindowsPreferences.ForgetInstallerLogs(logs);
        Assert.Equal(["velopack.log", "velopack_Other.log"], logs.GetFiles().Select(file => file.Name).Order(StringComparer.Ordinal));
        File.Delete(Path.Combine(logs.FullName, "velopack_Other.log"));
        WindowsPreferences.ForgetInstallerLogs(logs);
        Assert.False(Directory.Exists(logs.FullName));
    }

    [Fact]
    public void TheInstallerIsDescribedForShint()
    {
        var installer = Environment.GetEnvironmentVariable("SHINTVIEW_INSTALLER");
        Assert.SkipWhen(installer is null, "The installer is only built by the installer job.");
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(installer)!, "shint.json")));
        var root = file.RootElement;
        Assert.Equal("ShintView", root.GetProperty("name").GetString());
        Assert.Equal(
            $"https://github.com/VortexLabs-Arts/ShintView/releases/download/v{root.GetProperty("version").GetString()}/ShintView-Setup.exe",
            root.GetProperty("url").GetString());
        Assert.Equal(
            Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(installer!))),
            root.GetProperty("sha256").GetString());
    }

    [Fact]
    public void EachProgramSaysWhoMadeIt()
    {
        var installer = Environment.GetEnvironmentVariable("SHINTVIEW_INSTALLER");
        Assert.SkipWhen(installer is null, "The installer is only built by the installer job.");
        var folder = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(installer)!, "..", "ShintView"));
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(installer)!, "shint.json")));
        var version = file.RootElement.GetProperty("version").GetString()!;
        (string Program, string Description)[] programs =
        [
            (installer!, "ShintView"),
            (Path.Combine(folder, "ShintView.exe"), "ShintView"),
            (Path.Combine(folder, "ShintView.Scanner.exe"), "ShintView, disk reading"),
        ];
        var found = programs.Select(one => (one.Program, one.Description, Says: FileVersionInfo.GetVersionInfo(one.Program))).ToArray();
        foreach (var (program, _, says) in found)
        {
            output.WriteLine($"{Path.GetFileName(program)}: {says.ProductName} | {says.CompanyName} | {says.ProductVersion} | {says.FileVersion} | {says.FileDescription} | "
                + $"{IconsOf(program)} icons | {Run("pwsh", "-NoProfile", "-Command", $"(Get-AuthenticodeSignature '{program}').Status").Trim()}");
        }

        Assert.All(found, one =>
        {
            Assert.Equal("ShintView", one.Says.ProductName);
            Assert.Equal("VortexLabs-Arts", one.Says.CompanyName);
            Assert.StartsWith(version, one.Says.ProductVersion, StringComparison.Ordinal);
            Assert.Equal(one.Description, one.Says.FileDescription);
            Assert.True(IconsOf(one.Program) > 0);
        });
        Assert.All(["ShintView.exe", "ShintView.dll", "ShintView.Core.dll", "ShintView.Windows.dll", "ShintView.Scanner.exe"], name =>
        {
            var says = FileVersionInfo.GetVersionInfo(Path.Combine(folder, name));
            Assert.Equal(("ShintView", version), (says.ProductName, says.ProductVersion));
            Assert.Contains("VortexLabs-Arts", says.LegalCopyright, StringComparison.Ordinal);
            Assert.False(string.IsNullOrWhiteSpace(says.Comments));
        });
        Assert.All(["coreclr.dll", "System.Private.CoreLib.dll"], name =>
            Assert.Equal("Valid", Run("pwsh", "-NoProfile", "-Command", $"(Get-AuthenticodeSignature '{Path.Combine(folder, name)}').Status").Trim()));
    }

    [Fact]
    public void MicrosoftDefenderFindsNothing()
    {
        var installer = Environment.GetEnvironmentVariable("SHINTVIEW_INSTALLER");
        Assert.SkipWhen(installer is null, "The installer is only built by the installer job.");
        output.WriteLine(Run(
            "powershell.exe",
            "-NoProfile",
            "-Command",
            "Get-MpComputerStatus | Format-List AMRunningMode,AntivirusEnabled,RealTimeProtectionEnabled,AntivirusSignatureLastUpdated"));
        var defender = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Windows Defender", "MpCmdRun.exe");
        var release = Path.GetDirectoryName(installer)!;
        foreach (var place in new[] { release, Path.GetFullPath(Path.Combine(release, "..", "ShintView")) })
        {
            var answer = Run(defender, "-Scan", "-ScanType", "3", "-File", place, "-DisableRemediation");
            output.WriteLine(answer);
            Assert.Contains("found no threats", answer, StringComparison.Ordinal);
        }
    }

    private string Run(string program, params string[] arguments)
    {
        output.WriteLine($"{DateTime.Now:HH:mm:ss} {program} {string.Join(' ', arguments)}");
        using var process = Process.Start(new ProcessStartInfo(program, arguments) { RedirectStandardOutput = true })!;
        var reading = process.StandardOutput.ReadToEndAsync();
        if (!process.WaitForExit(TimeSpan.FromMinutes(2)))
        {
            RunningApp.Capture("jamais fini");
            Assert.Fail($"{program} never ended. Running: {string.Join(", ", Process.GetProcesses().Select(other => other.ProcessName).Order())}");
        }

        // A program started by this one can keep the output open after its end.
        var answer = reading.Wait(TimeSpan.FromSeconds(10)) ? reading.Result : "";
        Assert.True(process.ExitCode == 0, $"{program}: code {process.ExitCode}\n{answer}");
        return answer;
    }

    private static uint IconsOf(string program) => ExtractIconEx(program, -1, 0, 0, 0);

    [LibraryImport("shell32.dll", EntryPoint = "ExtractIconExW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint ExtractIconEx(string file, int index, nint large, nint small, uint count);

    private static string Version() => FileVersionInfo.GetVersionInfo(App).ProductVersion!.Split('+')[0];

    private static long SizeOf(string folder) =>
        new DirectoryInfo(folder).EnumerateFiles("*", SearchOption.AllDirectories).Sum(file => file.Length);

    private static string[] Traces()
    {
        string[] places =
        [
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.Programs),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Path.GetTempPath(),
        ];
        return
        [
            .. places.SelectMany(place => Directory.EnumerateFileSystemEntries(place))
                .Where(path => Path.GetFileName(path) is var name
                    && (name.Contains("shintview", StringComparison.OrdinalIgnoreCase) || name.Contains("velopack", StringComparison.OrdinalIgnoreCase))),
            .. Registry.CurrentUser.OpenSubKey(UninstallKey) is null ? Array.Empty<string>() : [UninstallKey],
            .. Registry.CurrentUser.OpenSubKey(RunKey)?.GetValue("ShintView") is null ? Array.Empty<string>() : [RunKey],
        ];
    }
}
