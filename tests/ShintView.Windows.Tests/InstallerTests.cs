using System.Diagnostics;
using System.Runtime.Versioning;
using System.Text.Json;
using FlaUI.Core.Definitions;
using Microsoft.Win32;
using ShintView.Windows.Desktop;
using ShintView.Windows.Programs;

namespace ShintView.Windows.Tests;

[SupportedOSPlatform("windows10.0.17763")]
public sealed class InstallerTests(ITestOutputHelper output)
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
        foreach (var process in Process.GetProcessesByName("ShintView"))
        {
            process.Kill();
            process.WaitForExit();
        }

        using (var app = new RunningApp(Process.Start(App)))
        {
            app.SkipWelcome();
            RunningApp.Capture("1 installee");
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
        RunningApp.Capture("4 desinstallee");
        var left = Traces().Except(before).ToArray();
        foreach (var file in left.Where(Directory.Exists).SelectMany(folder => Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)))
        {
            output.WriteLine($"Left behind: {file}");
        }

        Assert.Empty(left);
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
