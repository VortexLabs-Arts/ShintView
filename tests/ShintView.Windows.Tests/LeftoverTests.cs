using System.Diagnostics;
using System.Runtime.Versioning;
using Microsoft.Win32;
using ShintView.Core.Disk;
using ShintView.Core.Services;
using ShintView.Windows.Disk;

namespace ShintView.Windows.Tests;

[SupportedOSPlatform("windows10.0.17763")]
public sealed class LeftoverTests(ITestOutputHelper output) : IDisposable
{
    private const string Name = "Zorblax Painter";
    private const string Publisher = "Zorblax Works";
    private const string Uninstall = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\ShintViewLeftover";

    private static readonly string Roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    private static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

    private readonly string _elsewhere = Directory.CreateTempSubdirectory("shintview-").FullName;
    private readonly List<string> _links = [];
    private readonly WindowsDisk _disk = new("", new ProtectedScan("", null));

    private static FoundItem Application => new(Name, Publisher, 0, null, FileCategory.Applications)
    {
        ApplicationId = @"me\ShintViewLeftover",
        Publisher = Publisher,
    };

    public void Dispose()
    {
        Registry.CurrentUser.DeleteSubKey(Uninstall, throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKey($"{Uninstall}2", throwOnMissingSubKey: false);
        foreach (var link in _links)
        {
            Directory.Delete(link);
        }

        foreach (var folder in new[] { Roaming, Local }.SelectMany(root => Directory.GetDirectories(root, "Zorblax*")).Append(_elsewhere))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task OnlyTheFoldersOfTheApplicationAreFoundAndReallyGoToTheBin()
    {
        Write(Roaming, Name, "settings.json");
        Write(Roaming, "Zorblax Painter Pro", "settings.json");
        Write(Local, Publisher, "Painter", "cache.bin");
        Write(Local, Publisher, Name, "cache.bin");
        Write(Local, Publisher, "Other", "cache.bin");

        Declare("", Name);
        Assert.Empty(await _disk.FindLeftoversAsync(Application));
        Registry.CurrentUser.DeleteSubKey(Uninstall);

        var watch = Stopwatch.StartNew();
        var found = await _disk.FindLeftoversAsync(Application);
        output.WriteLine($"{found.Count} folders in {watch.ElapsedMilliseconds} ms");
        Assert.Equal(
            new[] { Path.Combine(Local, Publisher, Name), Path.Combine(Roaming, Name) }.Order(),
            found.Select(leftover => leftover.Path).Order());

        Assert.Equal(RecycleResult.Done, await _disk.RecycleAsync(Path.Combine(Roaming, Name), []));
        Assert.False(Directory.Exists(Path.Combine(Roaming, Name)));
        Assert.True(Directory.Exists(Path.Combine(Roaming, "Zorblax Painter Pro")));
        Assert.Single(await _disk.FindLeftoversAsync(Application));
    }

    [Fact]
    public async Task ALinkToAnotherFolderIsNeverOffered()
    {
        var precious = Write(_elsewhere, "precious.txt");
        Link(Path.Combine(Roaming, Name), _elsewhere);
        Write(Local, Name, "cache.bin");
        Link(Path.Combine(Local, Name, "inside"), _elsewhere);
        Directory.CreateDirectory(Path.Combine(_elsewhere, Name));
        Link(Path.Combine(Roaming, Publisher), _elsewhere);
        Assert.Empty(await _disk.FindLeftoversAsync(Application));
        Assert.True(File.Exists(precious));
    }

    [Fact]
    public async Task AFolderThatAnotherApplicationUsesIsNeverOffered()
    {
        Write(Roaming, Name, "program.exe");
        Declare("2", "Quibble", Path.Combine(Roaming, Name));
        Assert.Empty(await _disk.FindLeftoversAsync(Application));
        Registry.CurrentUser.DeleteSubKey($"{Uninstall}2");
        Assert.Single(await _disk.FindLeftoversAsync(Application));
    }

    private static void Declare(string number, string name, string folder = "")
    {
        using var key = Registry.CurrentUser.CreateSubKey($"{Uninstall}{number}");
        key.SetValue("DisplayName", name);
        key.SetValue("InstallLocation", folder);
        key.SetValue("UninstallString", "cmd.exe");
    }

    private static string Write(params string[] parts)
    {
        var file = Path.Combine(parts);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, "made by the test");
        return file;
    }

    private void Link(string from, string to)
    {
        using var process = Process.Start(new ProcessStartInfo("cmd.exe", ["/c", "mklink", "/J", from, to]))!;
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
        _links.Add(from);
    }
}
