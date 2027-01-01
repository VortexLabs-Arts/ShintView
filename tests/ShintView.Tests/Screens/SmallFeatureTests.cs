using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using ShintView.App.ViewModels;
using ShintView.App.Views;
using ShintView.Core.Services;
using ShintView.Core.Disk;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Screens;

public sealed class SmallFeatureTests
{
    [AvaloniaFact]
    public void PressingAProgramOpensItsSheet()
    {
        using var scene = new Scene();
        scene.GoTo(scene.Shell.Programs);
        Click(scene, scene.Window.GetVisualDescendants().OfType<TextBlock>().First(text => text.Text == "Discord"));
        var sheet = scene.Shell.Programs.Sheet!;
        Assert.Equal("Discord", sheet.Name);
        Assert.StartsWith("An app to talk and write with friends", sheet.About, StringComparison.Ordinal);
        sheet.OpenSiteCommand.Execute(null);
        Assert.Equal([new Uri("https://discord.com/")], scene.Browser.Opened);
        sheet.CloseCommand.Execute(null);
        Assert.Null(scene.Shell.Programs.Sheet);
    }

    [AvaloniaFact]
    public void EnterOpensTheSheetOfTheFocusedProgram()
    {
        using var scene = new Scene();
        scene.GoTo(scene.Shell.Programs);
        var line = scene.Window.GetVisualDescendants().OfType<ListBoxItem>().First(item => item is { IsEffectivelyVisible: true, DataContext: ProgramSlot });
        line.Focus(NavigationMethod.Tab);
        scene.Window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Scene.Settle();
        Assert.Equal(((ProgramSlot)line.DataContext!).Content.Name, scene.Shell.Programs.Sheet!.Name);
    }

    [AvaloniaFact]
    public void PressingTheCloseButtonDoesNotOpenTheSheet()
    {
        using var scene = new Scene();
        scene.GoTo(scene.Shell.Programs);
        Click(scene, scene.Window.GetVisualDescendants().OfType<Button>()
            .First(button => button is { IsEffectivelyVisible: true, DataContext: ProgramRow { CanClose: true } } && button.Content as string == "Close"));
        Assert.Null(scene.Shell.Programs.Sheet);
        Assert.Single(scene.Programs.Asked);
    }

    [AvaloniaFact]
    public void TheSheetAlsoOpensFromHome()
    {
        using var scene = new Scene();
        Click(scene, scene.Window.GetVisualDescendants().OfType<TextBlock>().First(text => text.Text == "Steam" && text.IsEffectivelyVisible));
        Assert.Equal("Steam", scene.Shell.Programs.Sheet!.Name);
        Assert.Same(scene.Shell.Home, scene.Shell.Current.Page);
    }

    [AvaloniaFact]
    public async Task AnUnknownProgramIsNotInvented()
    {
        using var scene = new Scene();
        await scene.Shell.Programs.OpenSheetAsync("astrohelper");
        var sheet = scene.Shell.Programs.Sheet!;
        Assert.Equal("ShintView does not know this program.", sheet.About);
        Assert.False(sheet.HasSite);
        Assert.Contains(sheet.Facts, fact => fact.Value == "Unknown publisher");
    }

    [AvaloniaTheory]
    [InlineData("defender")]
    [InlineData("explorer")]
    [InlineData("shintview")]
    public async Task AProtectedProgramHasNoCloseButton(string program)
    {
        using var scene = new Scene();
        await scene.Shell.Programs.OpenSheetAsync(program);
        Assert.False(scene.Shell.Programs.Sheet!.CanClose);
        Assert.NotEmpty(scene.Shell.Programs.Sheet.LockReason!);
    }

    [AvaloniaFact]
    public void AProgramIsStoppedAtStartupAndPutBack()
    {
        using var scene = new Scene();
        scene.GoTo(scene.Shell.Programs);
        scene.Shell.Programs.TabIndex = 1;
        Scene.Settle();
        var startup = scene.Shell.Programs.Startup!;
        startup.ChangeCommand.Execute(Row(startup, "Steam"));
        Assert.True(scene.Startup.Entries[0].IsEnabled);
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
        Assert.False(scene.Startup.Entries[0].IsEnabled);
        Assert.Equal("Disabled", Row(startup, "Steam").State);
        startup.ChangeCommand.Execute(Row(startup, "Steam"));
        Scene.Settle();
        Assert.True(scene.Startup.Entries[0].IsEnabled);
        Assert.Equal(["Steam starts with Windows again", "Steam no longer starts with Windows"], scene.Assistant.Journal.Select(entry => entry.Text));
    }

    [AvaloniaFact]
    public void AUsefulProgramComesWithAWarning()
    {
        using var scene = new Scene();
        scene.GoTo(scene.Shell.Programs);
        scene.Shell.Programs.TabIndex = 1;
        Scene.Settle();
        var startup = scene.Shell.Programs.Startup!;
        startup.ChangeCommand.Execute(Row(startup, "Microsoft OneDrive"));
        Assert.Contains("no longer sync", scene.Shell.Dialog!.Warning, StringComparison.Ordinal);
        scene.Shell.Dialog.CancelCommand.Execute(null);
        Assert.False(Row(startup, "Windows Security notification icon").CanChange);
    }

    [AvaloniaFact]
    public void ARefusalOfWindowsIsReported()
    {
        using var scene = new Scene();
        scene.Startup.Accepts = false;
        scene.GoTo(scene.Shell.Programs);
        scene.Shell.Programs.TabIndex = 1;
        Scene.Settle();
        var startup = scene.Shell.Programs.Startup!;
        startup.ChangeCommand.Execute(Row(startup, "Discord"));
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
        Assert.Equal("Windows refused", scene.Shell.Dialog!.Title);
        Assert.Equal("Enabled", Row(startup, "Discord").State);
        Assert.False(scene.Assistant.HasJournal);
    }

    [AvaloniaFact]
    public void TheListCountsEveryProgramAndStartsWithTheEnabledOnes()
    {
        using var scene = new Scene();
        scene.GoTo(scene.Shell.Programs);
        var startup = scene.Shell.Programs.Startup!;
        Assert.Equal("At startup (7)", startup.TabText);
        Assert.Contains(scene.Window.GetVisualDescendants().OfType<ListBoxItem>(), tab => tab.Content as string == "At startup (7)");
        Assert.Equal("Spotify", startup.Rows[^1].Entry.Name);
        startup.ChangeCommand.Execute(Row(startup, "AstroHelper"));
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
        Assert.Equal(["AstroHelper", "Spotify"], startup.Rows.TakeLast(2).Select(row => row.Entry.Name));
    }

    [AvaloniaFact]
    public void AProgramForTheWholePcIsChangedInTheSettingsOfWindows()
    {
        using var scene = new Scene();
        scene.GoTo(scene.Shell.Programs);
        scene.Shell.Programs.TabIndex = 1;
        Scene.Settle();
        Click(scene, scene.Window.GetVisualDescendants().OfType<Button>()
            .Single(button => button.IsEffectivelyVisible && button.Content as string == "Open Settings"));
        Assert.Equal(1, scene.Startup.SettingsOpened);
        Assert.Null(scene.Shell.Dialog);
    }

    [AvaloniaFact]
    public async Task TheRealStateIsReadAgainWhenShintViewComesBack()
    {
        using var scene = new Scene();
        scene.GoTo(scene.Shell.Programs);
        var startup = scene.Shell.Programs.Startup!;
        scene.Startup.Entries[0] = scene.Startup.Entries[0] with { IsEnabled = false };
        Assert.True(Row(startup, "Steam").Entry.IsEnabled);
        await scene.Shell.Programs.RefreshAsync();
        Assert.Equal("Disabled", Row(startup, "Steam").State);
        scene.Startup.Entries.RemoveAt(0);
        scene.GoTo(scene.Shell.Home);
        scene.GoTo(scene.Shell.Programs);
        Assert.Equal("At startup (6)", startup.TabText);
    }

    [AvaloniaFact]
    public void PressingANameOpensTheSheetEvenWhenTheProgramIsClosed()
    {
        using var scene = new Scene();
        scene.Shell.Programs.Show([.. scene.State.Programs.Where(program => program.Id != "spotify")]);
        scene.GoTo(scene.Shell.Programs);
        scene.Shell.Programs.TabIndex = 1;
        Scene.Settle();
        Click(scene, scene.Window.GetVisualDescendants().OfType<TextBlock>().First(text => text.Text == "Spotify" && text.IsEffectivelyVisible));
        var sheet = scene.Shell.Programs.Sheet!;
        Assert.Equal("Spotify", sheet.Name);
        Assert.Equal("An app to listen to music.", sheet.About);
        Assert.Contains(sheet.Facts, fact => fact.Value == "This program is closed.");
        Assert.False(sheet.CanClose);
    }

    [AvaloniaFact]
    public void ThePastIsToldWithoutAccusing()
    {
        using var scene = new Scene();
        Assert.Contains("Using the most at that moment", Assert.Single(scene.Shell.Home.Slowdowns).Programs, StringComparison.Ordinal);
        scene.Shell.Home.Show(SamplePc.Quiet);
        Assert.Equal("Nothing to report for the past hour", scene.Shell.Home.PastText);
        scene.Shell.Home.Show(SamplePc.JustOpened);
        Assert.StartsWith("Nothing to report since", scene.Shell.Home.PastText, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task TheDiagnosisIsShownThenCopiedWithoutPersonalData()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        scene.Shell.Home.Extras!.CopyDiagnosis.Execute(null);
        Scene.Settle();
        var dialog = scene.Shell.Dialog!;
        Assert.Contains("Your PC may slow down: memory is almost full", dialog.Excerpt, StringComparison.Ordinal);
        Assert.DoesNotContain("Camille", dialog.Excerpt, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(@"C:\", dialog.Excerpt, StringComparison.OrdinalIgnoreCase);
        var copied = "";
        await dialog.CopyAsync(text =>
        {
            copied = text;
            return Task.CompletedTask;
        });
        Assert.Equal(dialog.Excerpt, copied);
        Assert.Equal("Copied", dialog.CopyText);
        Assert.Same(dialog, scene.Shell.Dialog);
    }

    [AvaloniaTheory]
    [InlineData(true, "An unnamed program")]
    [InlineData(false, "Google Chrome")]
    public void ANameThatComesFromAFileStaysOutOfTheDiagnosis(bool isFromFile, string shown)
    {
        using var scene = new Scene();
        var main = scene.State.Verdict.Main;
        var verdict = scene.State.Verdict with { Main = main with { Program = main.Program! with { IsNamedAfterItsFile = isFromFile } } };
        scene.Shell.Home.Show(scene.State.Snapshot, verdict, scene.State.Programs, SamplePc.LastHour(scene.State));
        scene.Shell.Home.Extras!.CopyDiagnosis.Execute(null);
        Scene.Settle();
        Assert.Contains(shown, scene.Shell.Dialog!.Excerpt, StringComparison.Ordinal);
        Assert.Equal(!isFromFile, scene.Shell.Dialog.Excerpt!.Contains("Google Chrome", StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public void ReleasingTheDisksForgetsThem()
    {
        using var scene = new Scene();
        var disk = scene.Shell.Disk;
        var tree = Scan(scene);
        disk.FilterIndex = (int)DiskFilter.Largest;
        Scene.Settle();
        Assert.True(disk.HasFound);
        disk.Release();
        Scene.Settle();
        Assert.Null(disk.Tree);
        Assert.False(disk.HasFound);
        Assert.Equal(PageState.Empty, disk.State);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(tree.TryGetTarget(out _));
        Scan(scene);
        Assert.Equal(PageState.Ready, disk.State);
    }

    [AvaloniaFact]
    public void AScanStoppedByTheClosedWindowIsNotKept()
    {
        using var scene = new Scene();
        scene.Disk.PendingScan = new TaskCompletionSource<DiskTree>();
        var scan = scene.Shell.Disk.PrepareAsync();
        Scene.Settle();
        scene.Shell.Disk.Release();
        scene.Disk.PendingScan.TrySetResult(SampleDisk.Build());
        Scene.Settle();
        Assert.True(scan.IsCompleted);
        Assert.Null(scene.Shell.Disk.Tree);
        Assert.Equal(PageState.Empty, scene.Shell.Disk.State);
    }

    [AvaloniaFact]
    public void TheRecycleBinIsOnlyMeasuredAndOpened()
    {
        using var scene = new Scene();
        scene.GoTo(scene.Shell.Disk);
        Assert.Equal("Recycle Bin: 2.4\u00a0GB", scene.Shell.Disk.BinText);
        scene.Shell.Disk.OpenBinCommand.Execute(null);
        Assert.Equal(1, scene.Bin.Opened);
        Assert.Empty(scene.Disk.Recycled);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static WeakReference<DiskTree> Scan(Scene scene)
    {
        scene.ScanDisk();
        return new WeakReference<DiskTree>(scene.Shell.Disk.Tree!);
    }

    private static StartupRow Row(StartupViewModel startup, string name) => startup.Rows.Single(row => row.Entry.Name == name);

    [AvaloniaFact]
    public void TheBinAndThePlaceUsedFollowWindowsWhenTheWindowComesBack()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        var disk = scene.Shell.Disk;
        var tree = disk.Tree;
        Assert.Equal("Recycle Bin: 2.4\u00A0GB", disk.BinText);
        Assert.Equal("395\u00A0GB of 476\u00A0GB", disk.SelectedDrive!.Usage);

        EmptyTheBin(scene);
        scene.Window.Activate();
        Scene.Settle();

        Assert.Equal("Recycle Bin empty", disk.BinText);
        Assert.Equal("390\u00A0GB of 476\u00A0GB", disk.SelectedDrive!.Usage);
        Assert.Same(tree, disk.Tree);
        Assert.Single(scene.Disk.Scans);
    }

    [AvaloniaFact]
    public async Task TheBinIsReadAgainRegularlyOnlyWhileTheDiskPageIsShown()
    {
        using var scene = new Scene();
        scene.GoTo(scene.Shell.Disk);
        EmptyTheBin(scene);
        await Task.Delay(DiskView.Pace * 1.5, TestContext.Current.CancellationToken);
        Assert.Equal(0, scene.Shell.Disk.BinSize);

        scene.GoTo(scene.Shell.Home);
        scene.Bin.Size = 1000;
        await Task.Delay(DiskView.Pace * 1.5, TestContext.Current.CancellationToken);
        Assert.Equal(0, scene.Shell.Disk.BinSize);
    }

    private static void EmptyTheBin(Scene scene)
    {
        scene.Bin.Size = 0;
        scene.Disk.Drives = [SampleDisk.Main with { Used = 390L << 30 }];
    }

    internal static void Click(Scene scene, Control control)
    {
        var point = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), scene.Window)!.Value;
        scene.Window.MouseDown(point, MouseButton.Left);
        scene.Window.MouseUp(point, MouseButton.Left);
        Scene.Settle();
    }
}
