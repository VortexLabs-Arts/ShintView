using System.Diagnostics;
using System.Runtime.Versioning;
using Microsoft.Win32;
using ShintView.Core.Disk;
using ShintView.Core.Services;
using ShintView.Windows.Disk;
using ShintView.Windows.Programs;

namespace ShintView.Windows.Tests;

[SupportedOSPlatform("windows10.0.17763")]
public sealed class InstalledTests(ITestOutputHelper output)
{
    private const string Uninstall = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\ShintViewTest";

    [Fact]
    public async Task AProgramIsListedWithItsRealSizeAndOpensItsOwnUninstaller()
    {
        using var drive = new TestDrive();
        drive.Write(@"Games\steamapps\common\Test Game\data.bin", 9 << 20, 1);
        try
        {
            using (var key = Registry.CurrentUser.CreateSubKey(Uninstall))
            {
                key.SetValue("DisplayName", "Test Game");
                key.SetValue("InstallLocation", $"{drive.Root.Replace('\\', '/')}Games/steamapps/common/Test Game/");
                key.SetValue("InstallDate", "20260102");
                key.SetValue("UninstallString", $"\"{TestProgram.Location}\" window");
            }

            var disk = new WindowsDisk(Path.GetTempPath(), new ProtectedScan("", null));
            var tree = FolderScan.Run(drive.Drive, new Progress<ScanProgress>(), TestContext.Current.CancellationToken);
            var item = Assert.Single((await disk.FindAsync(
                tree, DiskFilter.Applications, new Progress<double>(), TestContext.Current.CancellationToken)).Items);
            Assert.Equal(("Test Game", 9L << 20, FileCategory.Games), (item.Name, item.Size, item.Category));
            Assert.Equal(new DateTime(2026, 1, 2), item.Modified);
            Assert.Equal(RecycleResult.Locked, RecycleGuard.Check(drive.Root + "Games", out _));

            var before = Processes();
            Assert.True(disk.Uninstall(item.ApplicationId!));
            var opened = Assert.Single(Processes().Except(before));
            Process.GetProcessById(opened).Kill();
            Assert.False(disk.Uninstall(@"me\Nothing"));
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKey(Uninstall, throwOnMissingSubKey: false);
        }

        static HashSet<int> Processes() =>
            [.. Process.GetProcessesByName(Path.GetFileNameWithoutExtension(TestProgram.Location)).Select(process => process.Id)];
    }

    [Fact]
    public void AProgramBehindAJunctionIsLocked()
    {
        using var drive = new TestDrive();
        drive.Write(@"Moved\Test Program\data.bin", 100, 1);
        var junction = Path.Combine(Path.GetTempPath(), $"shintview-{Guid.NewGuid():N}");
        TestDrive.Run("cmd.exe", "/c", "mklink", "/J", junction, drive.Root + "Moved");
        try
        {
            Assert.Equal(RecycleResult.Done, RecycleGuard.Check(drive.Root + @"Moved\Test Program", out _));
            using (var key = Registry.CurrentUser.CreateSubKey(Uninstall))
            {
                key.SetValue("DisplayName", "Test Program");
                key.SetValue("InstallLocation", Path.Combine(junction, "Test Program"));
                key.SetValue("UninstallString", "cmd.exe");
            }

            Assert.Equal(RecycleResult.Locked, RecycleGuard.Check(drive.Root + @"Moved\Test Program", out _));
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKey(Uninstall, throwOnMissingSubKey: false);
            Directory.Delete(junction);
        }
    }

    [Fact]
    public void ThisPcHasPrograms()
    {
        var tree = new DiskTreeBuilder(@"C:\").Build();
        var programs = InstalledPrograms.On(tree);
        foreach (var program in programs.Take(25))
        {
            output.WriteLine($"{program.Size / 1e6,8:0} MB  {program.Name}  ({program.Location})");
        }

        Assert.NotEmpty(programs);
    }

    [Fact]
    public void AnUninstallCommandIsReadWithOrWithoutQuotes()
    {
        var program = TestProgram.Location;
        Assert.Equal((program, "/x \"a b\""), InstalledPrograms.Split($"\"{program}\" /x \"a b\""));
        Assert.Equal((program, "/x"), InstalledPrograms.Split($"{program} /x"));
        Assert.Equal((program, ""), InstalledPrograms.Split(program));
        Assert.Equal(
            (Path.Combine(Environment.SystemDirectory, "MsiExec.exe"), "/X{00000000-0000-0000-0000-000000000000}"),
            InstalledPrograms.Split("MsiExec.exe /I{00000000-0000-0000-0000-000000000000}"));
        Assert.Equal(
            (Path.Combine(Environment.SystemDirectory, "rundll32.exe"), "dfshim.dll,ShArpMaintain Test.application"),
            InstalledPrograms.Split("rundll32.exe dfshim.dll,ShArpMaintain Test.application"));
        Assert.Null(InstalledPrograms.Split(@"C:\Nothing\gone.exe /x"));
        Assert.Null(InstalledPrograms.Split(""));
    }
}
