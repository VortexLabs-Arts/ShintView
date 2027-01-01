using System.Diagnostics;
using System.Runtime.Versioning;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using Microsoft.Win32;
using ShintView.Core.Disk;
using ShintView.Core.Services;
using ShintView.Core.Settings;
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
            Assert.Equal(UninstallResult.Opened, await disk.UninstallAsync(item.ApplicationId!));
            var opened = Assert.Single(Processes().Except(before));
            Process.GetProcessById(opened).Kill();
            Assert.Equal(UninstallResult.Failed, await disk.UninstallAsync(@"me\Nothing"));
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKey(Uninstall, throwOnMissingSubKey: false);
        }

        static HashSet<int> Processes() =>
            [.. Process.GetProcessesByName(Path.GetFileNameWithoutExtension(TestProgram.Location)).Select(process => process.Id)];
    }

    [Fact]
    public async Task ASharedFolderIsNeverCountedForOneProgram()
    {
        using var drive = new TestDrive();
        drive.Write(@"Alone\data.bin", 9 << 20, 1);
        drive.Write(@"Shared\data.bin", 9 << 20, 2);
        drive.Write(@"Suite\Inside\data.bin", 9 << 20, 3);
        drive.Write(@"Personal\Cloud\film.mp4", 9 << 20, 4);
        var oneDrive = Environment.GetEnvironmentVariable("OneDrive");
        Environment.SetEnvironmentVariable("OneDrive", drive.Root + @"Personal\Cloud");
        try
        {
            Declare("Alone", 1);
            Declare("Twin A", 2000, "Shared");
            Declare("Twin B", null, @"SHARED\");
            Declare("Suite", 3000);
            Declare("Inside", 1, @"Suite\Inside");
            Declare("Personal", 4000);
            var disk = new WindowsDisk(Path.GetTempPath(), new ProtectedScan("", null));
            var tree = FolderScan.Run(drive.Drive, new Progress<ScanProgress>(), TestContext.Current.CancellationToken);
            var found = await disk.FindAsync(tree, DiskFilter.Applications, new Progress<double>(), TestContext.Current.CancellationToken);
            Assert.Equal(
                [("Alone", 9L << 20, false), ("Inside", 9L << 20, false), ("Personal", 4000L << 10, true), ("Suite", 3000L << 10, true), ("Twin A", 2000L << 10, true), ("Twin B", 0L, false)],
                found.Items.Select(item => (item.Name, item.Size, item.IsEstimated)).OrderBy(item => item.Name, StringComparer.Ordinal));
        }
        finally
        {
            Environment.SetEnvironmentVariable("OneDrive", oneDrive);
            foreach (var name in new[] { "Alone", "Twin A", "Twin B", "Suite", "Inside", "Personal" })
            {
                Registry.CurrentUser.DeleteSubKey($"{Uninstall}{name}", throwOnMissingSubKey: false);
            }
        }

        void Declare(string name, int? kilobytes, string? folder = null)
        {
            using var key = Registry.CurrentUser.CreateSubKey($"{Uninstall}{name}");
            key.SetValue("DisplayName", name);
            key.SetValue("InstallLocation", drive.Root + (folder ?? name));
            key.SetValue("UninstallString", "cmd.exe");
            if (kilobytes is { } size)
            {
                key.SetValue("EstimatedSize", size);
            }
        }
    }

    [Fact]
    public async Task AnUninstallerThatHandsOverIsNotOpenedTwice()
    {
        using var drive = new TestDrive();
        const string Id = @"me\ShintViewTest";
        DeclareWithUninstaller(drive.Root);
        try
        {
            var disk = new WindowsDisk(Path.GetTempPath(), new ProtectedScan("", null));
            Assert.Equal(UninstallResult.Opened, await disk.UninstallAsync(Id));
            var uninstaller = UninstallerAlone();
            Assert.Equal(UninstallResult.AlreadyOpen, await disk.UninstallAsync(Id));
            Assert.Contains(Id, await disk.FindInstalledAsync());
            uninstaller.CloseMainWindow();
            Assert.True(uninstaller.WaitForExit(10_000));
            Assert.DoesNotContain(Id, await disk.FindInstalledAsync());
            Assert.Equal(UninstallResult.Failed, await disk.UninstallAsync(Id));
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKey(Uninstall, throwOnMissingSubKey: false);
        }
    }

    [Fact]
    public async Task AnUninstallerInsideAnotherProgramCanBeOpenedAgain()
    {
        using var drive = new TestDrive();
        const string Id = @"me\ShintViewTest";
        DeclareWithUninstaller(drive.Root, "uninstall-window", "steam://uninstall/1");
        try
        {
            var disk = new WindowsDisk(Path.GetTempPath(), new ProtectedScan("", null));
            Assert.Equal(UninstallResult.Opened, await disk.UninstallAsync(Id));
            using var launcher = UninstallerAlone();
            Assert.Equal(UninstallResult.Opened, await disk.UninstallAsync(Id));
            foreach (var opened in Process.GetProcessesByName(launcher.ProcessName))
            {
                opened.Kill();
                await opened.WaitForExitAsync(TestContext.Current.CancellationToken);
            }
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKey(Uninstall, throwOnMissingSubKey: false);
        }
    }

    [Fact]
    public void AProgramRemovedWithoutAWindowLeavesTheList()
    {
        using var drive = new TestDrive();
        drive.Write(@"Test Game\data.bin", 9 << 20, 1);
        DeclareWithUninstaller(drive.Root, "uninstall-silent");
        try
        {
            using var app = new RunningApp(settings: new AppSettings { HasFinishedWelcome = true, Language = "en" });
            app.AnalyzeDrive(drive.Root);
            app.Click("Games and apps");
            app.Find("Test Game");
            app.Click("Uninstall", ControlType.Button);
            app.FindLast("Uninstall", ControlType.Button).Click();
            app.WaitUntilGone("Test Game");
            app.Quit();
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKey(Uninstall, throwOnMissingSubKey: false);
        }
    }

    [Fact]
    public void TheRealWindowForgetsAnUninstalledProgram()
    {
        using var drive = new TestDrive();
        drive.Write(@"Test Game\data.bin", 9 << 20, 1);
        DeclareWithUninstaller(drive.Root);
        try
        {
            using var app = new RunningApp(settings: new AppSettings { HasFinishedWelcome = true, Language = "en" });
            app.AnalyzeDrive(drive.Root);
            app.Click("Games and apps");
            app.Find("Test Game");
            app.Click("Uninstall", ControlType.Button);
            app.FindLast("Uninstall", ControlType.Button).Click();
            var uninstaller = UninstallerAlone();
            RunningApp.Capture("17 desinstalleur ouvert");
            app.Window.Focus();
            app.Find("Test Game");
            app.Window.Automation.FromHandle(uninstaller.MainWindowHandle).SetForeground();
            Thread.Sleep(500);
            uninstaller.CloseMainWindow();
            Assert.True(uninstaller.WaitForExit(10_000));
            app.WaitUntilGone("Test Game");
            RunningApp.Capture("18 programme parti");
            app.Quit();
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKey(Uninstall, throwOnMissingSubKey: false);
        }
    }

    [Fact]
    public void TheInstalledTabListsRealApplicationsAndForgetsTheUninstalledOne()
    {
        using var drive = new TestDrive();
        DeclareWithUninstaller(drive.Root, "uninstall-silent");
        using (var key = Registry.CurrentUser.CreateSubKey(Uninstall))
        {
            key.SetValue("Publisher", "ShintView tests");
            key.SetValue("DisplayVersion", "1.2.3");
            key.SetValue("DisplayIcon", $"{Environment.SystemDirectory}\\shell32.dll,3");
        }

        try
        {
            using var app = new RunningApp(settings: new AppSettings { HasFinishedWelcome = true, Language = "en", Appearance = Appearance.Light });
            app.Click("Programs", ControlType.ListItem);
            app.Click("Installed");
            WaitForTheList(app, "Uninstall ");
            RunningApp.Capture("19 installees clair");
            app.Find("Search for a program", ControlType.Edit).AsTextBox().Enter("Test Game");
            app.Find("ShintView tests");
            app.Find("Unknown size");
            RunningApp.Capture("20 installees recherche");
            app.Click("Test Game");
            app.Find("1.2.3");
            RunningApp.Capture("21 fiche d'une application");
            app.Click("Back", ControlType.Button);
            app.Click("Uninstall Test Game", ControlType.Button);
            RunningApp.Capture("22 desinstaller depuis installees");
            app.Click("Uninstall", ControlType.Button);
            app.WaitUntilGone("Test Game");
            app.Find("No installed application is called “Test Game”");
            app.Quit();
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKey(Uninstall, throwOnMissingSubKey: false);
        }

        using var dark = new RunningApp(settings: new AppSettings { HasFinishedWelcome = true, Language = "fr", Appearance = Appearance.Dark });
        dark.Click("Programmes", ControlType.ListItem);
        dark.Click("Installées");
        WaitForTheList(dark, "Désinstaller ");
        RunningApp.Capture("23 installees sombre");
        dark.Quit("Quitter ShintView");

        static void WaitForTheList(RunningApp app, string button)
        {
            RunningApp.WaitFor("the installed applications", () => app.Window
                .FindAllDescendants(condition => condition.ByControlType(ControlType.Button))
                .FirstOrDefault(found => found.Name.StartsWith(button, StringComparison.Ordinal)));
            Thread.Sleep(2000);
        }
    }

    private static void DeclareWithUninstaller(string root, string kind = "uninstall", string address = "")
    {
        using var key = Registry.CurrentUser.CreateSubKey(Uninstall);
        key.SetValue("DisplayName", "Test Game");
        key.SetValue("InstallLocation", root + "Test Game");
        key.SetValue("UninstallString", $"\"{TestProgram.Location}\" {kind} {Uninstall} {address}");
    }

    private static Process UninstallerAlone() => RunningApp.WaitFor("the uninstaller", () =>
        Process.GetProcessesByName(Path.GetFileNameWithoutExtension(TestProgram.Location)) is [{ MainWindowTitle: "ShintView test uninstaller" } alone]
            ? alone
            : null);

    [Fact]
    public async Task AnApplicationInAppDataNeverGoesToTheBinAndPersonalFilesStillDo()
    {
        var name = $"ShintViewTest{Guid.NewGuid():N}";
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var downloads = WindowsDisk.DownloadsFolder;
        var maker = Path.Combine(local, name);
        var application = Path.Combine(maker, "Test App");
        var silent = Path.Combine(local, $"{name} silent");
        var installers = Path.Combine(downloads, name);
        var sandbox = @"C:\avast! sandbox";
        var ownsSandbox = !Directory.Exists(sandbox);
        var program = Write(application, @"current\app.exe", 2 << 20);
        var uninstaller = Write(application, "uninstall.exe", 10);
        var silentProgram = Write(silent, "app.exe", 10);
        var silentUninstaller = Write(silent, "remove.exe", 10);
        var installer = Write(installers, "setup.exe", 2 << 20);
        var letter = Write(installers, "letter.txt", 10);
        var left = Write(local, $@"{name} left\cache.bin", 10);
        var trapped = Write(sandbox, $"{name}.bin", 10);
        string[] keys = ["", " silent", " wide", " installer", " profile"];
        try
        {
            Declare("", "Test App", application, program, uninstaller);
            Declare(" silent", "Silent App", "", silentProgram, silentUninstaller);
            Declare(" wide", "Wide App", downloads, "", "cmd.exe");
            Declare(" installer", "Careless App", installers, "", "cmd.exe");
            Declare(" profile", "Huge App", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "", "cmd.exe");

            var disk = new WindowsDisk(Path.GetTempPath(), new ProtectedScan("", null));
            var places = await disk.FindProtectedAsync();
            foreach (var path in new[] { application, program, uninstaller, Path.GetDirectoryName(program)!, maker })
            {
                Assert.Equal(RecycleResult.Locked, await disk.RecycleAsync(path, []));
                Assert.Equal(new Protection(ProtectionKind.Application, "Test App"), places.Of(path));
            }

            Assert.Equal(RecycleResult.Locked, await disk.RecycleAsync(program.ToUpperInvariant(), []));
            Assert.Equal(RecycleResult.Locked, await disk.RecycleAsync(silentProgram, []));
            Assert.Equal(new Protection(ProtectionKind.Application, "Silent App"), places.Of(silent));
            Assert.Equal(RecycleResult.Locked, await disk.RecycleAsync(trapped, []));
            Assert.Equal(ProtectionKind.Antivirus, places.Of(trapped).Kind);
            Assert.Equal(RecycleResult.Locked, await disk.RecycleAsync(sandbox, []));
            Assert.True(File.Exists(program) && File.Exists(uninstaller) && File.Exists(silentProgram) && File.Exists(trapped));

            var tree = new DiskTreeBuilder(@"C:\");
            var folder = DiskTree.Root;
            foreach (var part in maker[3..].Split('\\').Append("Test App").Append("current"))
            {
                folder = tree.AddFolder(folder, part, default);
            }

            tree.AddFile(folder, "app.exe", 2 << 20, default, FileCategory.Applications);
            folder = DiskTree.Root;
            foreach (var part in installers[3..].Split('\\'))
            {
                folder = tree.AddFolder(folder, part, default);
            }

            File.Copy(program, Path.Combine(installers, "copy.exe"));
            tree.AddFile(folder, "setup.exe", 2 << 20, default, FileCategory.Applications);
            tree.AddFile(folder, "copy.exe", 2 << 20, default, FileCategory.Applications);
            File.Copy(program, installer, overwrite: true);
            var copies = await disk.FindAsync(tree.Build(), DiskFilter.Duplicates, new Progress<double>(), TestContext.Current.CancellationToken);
            Assert.Equal(["copy.exe", "setup.exe"], copies.Items.Select(item => item.Name).Order());

            foreach (var path in new[] { installer, letter, installers, Path.GetDirectoryName(left)! })
            {
                Assert.False(places.IsLocked(path));
                Assert.Equal(RecycleResult.Done, await disk.RecycleAsync(path, []));
                Assert.False(Path.Exists(path));
            }
        }
        finally
        {
            foreach (var key in keys)
            {
                Registry.CurrentUser.DeleteSubKey(Uninstall + key, throwOnMissingSubKey: false);
            }

            foreach (var folder in new[] { maker, silent, installers, Path.GetDirectoryName(left)! }.Where(Directory.Exists))
            {
                Directory.Delete(folder, recursive: true);
            }

            File.Delete(trapped);
            if (ownsSandbox)
            {
                Directory.Delete(sandbox);
            }
        }

        static string Write(string folder, string name, int length)
        {
            var path = Path.Combine(folder, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, new byte[length]);
            return path;
        }

        static void Declare(string key, string name, string folder, string icon, string uninstaller)
        {
            using var entry = Registry.CurrentUser.CreateSubKey(Uninstall + key);
            entry.SetValue("DisplayName", name);
            entry.SetValue("InstallLocation", folder);
            entry.SetValue("DisplayIcon", icon);
            entry.SetValue("UninstallString", $"\"{uninstaller}\"");
        }
    }

    [Fact]
    public void TheRealWindowSendsToTheUninstallerInsteadOfTheBin()
    {
        using var drive = new TestDrive();
        drive.Write(@"Users\Test\AppData\Local\Test Game\data.bin", 9 << 20, 1);
        drive.Write(@"Users\Test\Downloads\data copy.bin", 9 << 20, 1);
        DeclareWithUninstaller(drive.Root + @"Users\Test\AppData\Local\");
        try
        {
            using var app = new RunningApp(settings: new AppSettings { HasFinishedWelcome = true, Language = "en", Appearance = Appearance.Light });
            app.AnalyzeDrive(drive.Root);
            app.Find("Search by name", ControlType.Edit).AsTextBox().Text = "data";
            Assert.NotNull(Row("data copy.bin").FindFirstDescendant(condition => condition.ByName("Move to Recycle Bin")));
            var row = Row("data.bin");
            Assert.Null(row.FindFirstDescendant(condition => condition.ByName("Move to Recycle Bin")));
            row.FindFirstDescendant(condition => condition.ByControlType(ControlType.Button))!.Click();
            RunningApp.WaitFor("the reason", () => app.OnDesktop("Test Game, an installed application, is here. Uninstall it to free this space."));
            RunningApp.Capture("24 application protegee");
            app.OnDesktop("See in Installed")!.Click();
            app.Find("Uninstall Test Game", ControlType.Button);
            RunningApp.Capture("25 vers le desinstalleur");
            app.Quit();

            AutomationElement Row(string name) => RunningApp.WaitFor(name, () => app.Window
                .FindAllDescendants(condition => condition.ByControlType(ControlType.ListItem))
                .FirstOrDefault(item => item.Name.StartsWith($"{name},", StringComparison.Ordinal)));
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKey(Uninstall, throwOnMissingSubKey: false);
        }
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
    public void TheApplicationsOfThisPcHaveTheirRealIcons()
    {
        var icons = new ProgramIcons();
        Assert.NotNull(icons.Load($"{Environment.SystemDirectory}\\shell32.dll,3"));
        Assert.NotNull(icons.Load($"{Environment.SystemDirectory}\\shell32.dll,-4"));
        Assert.NotNull(icons.Load($"{Environment.SystemDirectory}\\notepad.exe,0"));
        Assert.Null(icons.Load(@"C:\Nothing\gone.exe,0"));
        var copy = Path.Combine(Path.GetTempPath(), $"shintview-{Guid.NewGuid():N}");
        File.Copy(Path.Combine(Environment.SystemDirectory, "notepad.exe"), copy);
        Assert.Equal(icons.Load($"{Environment.SystemDirectory}\\notepad.exe,0")!.Bgra, icons.Load(copy)!.Bgra);
        File.Delete(copy);
        var applications = InstalledPrograms.All();
        foreach (var application in applications)
        {
            output.WriteLine($"{(application.Icon is { } icon && icons.Load(icon) is not null ? "icon" : "none")}  {application.Name}  {application.Version}  {application.Icon}");
        }

        Assert.Equal(applications.Count, applications.Select(application => application.ApplicationId).Distinct().Count());
        Assert.NotNull(icons.Load(applications.First(application => application.Name == "Google Chrome").Icon!));
        Assert.True(applications.Count(application => application.Icon is { } icon && icons.Load(icon) is not null) > applications.Count / 4);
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
