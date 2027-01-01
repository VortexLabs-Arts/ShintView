using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using ShintView.App.ViewModels;
using ShintView.Core.Disk;
using ShintView.Core.Measures;
using ShintView.Core.Services;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Screens;

public sealed class InstalledTabTests
{
    [AvaloniaFact]
    public void TheInstalledApplicationsAreListedWithoutReadingTheDisk()
    {
        using var scene = new Scene();
        var installed = Open(scene);
        Assert.Empty(scene.Disk.Scans);
        Assert.Equal(SampleDiskActions.Installed.Select(application => application.Name).Order(StringComparer.Ordinal), Names(installed));
        var chrome = RowOf(installed, "Google Chrome");
        Assert.Equal("Google LLC", chrome.Publisher);
        Assert.Equal("717\u00A0MB", chrome.Size);
        Assert.NotEmpty(chrome.Date);
        Assert.NotNull(chrome.Picture);
        Assert.Contains("Microsoft Store apps are not in this list.", TextsOf(scene));
    }

    [AvaloniaFact]
    public void WhatIsUnknownIsNeverInvented()
    {
        using var scene = new Scene();
        var installed = Open(scene);
        Assert.Equal("Unknown size", RowOf(installed, "Blender 4.5").Size);
        var handBrake = RowOf(installed, "HandBrake");
        Assert.Equal(("Unknown publisher", "", null), (handBrake.Publisher, handBrake.Date, handBrake.Picture));
        Assert.Equal("H", handBrake.Initial);
    }

    [AvaloniaFact]
    public void TheListIsSortedAndUnknownValuesStayLast()
    {
        using var scene = new Scene();
        var installed = Open(scene);
        installed.SortByCommand.Execute(DiskSort.Size);
        Assert.Equal("Hogwarts Legacy", Names(installed)[0]);
        Assert.Equal("Blender 4.5", Names(installed)[^1]);
        installed.SortByCommand.Execute(DiskSort.Size);
        Assert.Equal("HandBrake", Names(installed)[0]);
        Assert.Equal("Blender 4.5", Names(installed)[^1]);
        installed.SortByCommand.Execute(DiskSort.Date);
        Assert.Equal("Google Chrome", Names(installed)[0]);
        Assert.Equal("HandBrake", Names(installed)[^1]);
        Scene.Settle();
        SmallFeatureTests.Click(scene, scene.Window.GetVisualDescendants().OfType<Button>()
            .Single(button => button is { IsEffectivelyVisible: true, DataContext: SortHeader { Sort: DiskSort.Name } }));
        Assert.Equal("Adobe Photoshop 2025", Names(installed)[0]);
    }

    [AvaloniaFact]
    public void TheListIsSearchedByNameAndEachTabStartsAgain()
    {
        using var scene = new Scene();
        var installed = Open(scene);
        scene.Shell.Programs.Search = "CHROME";
        Assert.Equal(["Google Chrome"], Names(installed));
        scene.Shell.Programs.Search = "nothing like this";
        Assert.True(installed.IsEmpty);
        scene.Shell.Programs.TabIndex = 0;
        Scene.Settle();
        Assert.Equal("", scene.Shell.Programs.Search);
        Assert.True(scene.Shell.Programs.IsReady);
        Assert.True(installed.IsReady);
    }

    [AvaloniaFact]
    public void TheTabWorksWithTheKeyboard()
    {
        using var scene = new Scene();
        Open(scene);
        var line = scene.Window.GetVisualDescendants().OfType<ListBoxItem>().First(item => item is { IsEffectivelyVisible: true, DataContext: InstalledSlot });
        line.Focus(NavigationMethod.Tab);
        scene.Window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.None);
        scene.Window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Scene.Settle();
        Assert.Equal("Baldur's Gate 3", scene.Shell.Programs.Sheet!.Name);
        Assert.Contains(scene.Shell.Programs.Sheet.Facts, fact => fact == new DialogFact("Version", "4.1.1"));
    }

    [AvaloniaFact]
    public void UninstallingAsksFirstAndTheLineLeavesTheList()
    {
        var clock = new SampleTimer();
        using var scene = new Scene(clock: clock);
        var installed = Open(scene);
        var button = scene.Window.GetVisualDescendants().OfType<Button>().Single(button => AutomationProperties.GetName(button) == "Uninstall Discord");
        SmallFeatureTests.Click(scene, button);
        scene.Shell.Dialog!.CancelCommand.Execute(null);
        Scene.Settle();
        Assert.Empty(scene.Disk.Uninstalled);

        SmallFeatureTests.Click(scene, button);
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
        Assert.Equal(["Discord"], scene.Disk.Uninstalled);
        Assert.Contains("Discord", Names(installed));
        scene.Disk.NoLongerInstalled.Add("Discord");
        Assert.Equal(TimeSpan.FromSeconds(3), clock.Delay);
        clock.Fire();
        WaitUntil(() => !Names(installed).Contains("Discord"));
        Assert.Equal(SampleDiskActions.Installed.Count - 1, installed.Slots.Count);
    }

    [AvaloniaFact]
    public void TheListIsReadAgainWhenShintViewComesBack()
    {
        using var scene = new Scene();
        var installed = Open(scene);
        scene.Disk.NoLongerInstalled.Add("Ollama");
        scene.Window.Activate();
        WaitUntil(() => !Names(installed).Contains("Ollama"));
    }

    [AvaloniaFact]
    public void AnUnreadableListSaysSoAndTheSettingsOfWindowsStayClose()
    {
        using var scene = new Scene();
        scene.Disk.CannotReadApplications = true;
        var installed = Open(scene, PageState.Failed);
        Assert.True(installed.IsFailed);
        installed.OpenWindowsSettingsCommand.Execute(null);
        Assert.Equal([WindowsPage.Applications], scene.Pages.Opened);
    }

    [AvaloniaFact]
    public void TwoInstalledVersionsAreToldWithTheirFolderAndNeverJudged()
    {
        using var scene = new Scene();
        var installed = Open(scene);
        Assert.Equal("Blender Foundation, 2 versions installed", RowOf(installed, "Blender 4.5").Publisher);
        Assert.Equal("Google LLC", RowOf(installed, "Google Chrome").Publisher);

        scene.Shell.Programs.OpenSheetAsync(RowOf(installed, "Blender 4.5").Application);
        Scene.Settle();
        var sheet = scene.Shell.Programs.Sheet!;
        const string Other = @"C:\Users\Camille\AppData\Local\Programs\Blender 4.2";
        Assert.Contains(new DialogFact("Version", "4.5.0"), sheet.Facts);
        Assert.Contains(new DialogFact("Other version", $"4.2.1\n{Other}"), sheet.Facts);
        Assert.Contains(TextsOf(scene), text => text?.Contains("They are not duplicates. Its uninstaller takes care of them.", StringComparison.Ordinal) == true);

        scene.Shell.Programs.Show([new ProgramUsage($@"{Other}\blender.exe", "Blender", ProgramLock.None, [])]);
        Assert.Contains(new DialogFact("Version", "4.5.0"), sheet.Facts);
        Assert.Contains(new DialogFact("Other version", $"4.2.1, open right now\n{Other}"), sheet.Facts);
        sheet.CloseCommand.Execute(null);

        installed.UninstallCommand.Execute(RowOf(installed, "Blender 4.5"));
        Scene.Settle();
        var dialog = scene.Shell.Dialog!;
        Assert.Contains(new DialogFact("Other version", $"4.2.1, open right now\n{Other}"), dialog.Facts);
        Assert.EndsWith("An application often has several .exe files that go together. They are not duplicates. Its uninstaller takes care of them.", dialog.Text, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task TheSheetOfAnOpenProgramAlsoExplainsTheFilesOfItsApplication()
    {
        using var scene = new Scene();
        const string Chrome = @"C:\Program Files\Google\Chrome\Application\chrome.exe";
        scene.Shell.Programs.Show([.. scene.State.Programs, new ProgramUsage(Chrome, "Google Chrome", ProgramLock.None, [])]);
        await scene.Shell.Programs.OpenSheetAsync(Chrome);
        Assert.True(scene.Shell.Programs.Sheet!.HasSeveralFiles);
        await scene.Shell.Programs.OpenSheetAsync("astrohelper");
        Assert.False(scene.Shell.Programs.Sheet!.HasSeveralFiles);
    }

    internal static InstalledViewModel Open(Scene scene, PageState expected = PageState.Ready)
    {
        scene.GoTo(scene.Shell.Programs);
        scene.Shell.Programs.TabIndex = 2;
        var installed = scene.Shell.Programs.Installed;
        WaitUntil(() => installed.State == expected
            && (expected != PageState.Ready || installed.Slots.Any(slot => slot.Content.Picture is not null)));
        return installed;
    }

    internal static void WaitUntil(Func<bool> isTrue)
    {
        Assert.True(SpinWait.SpinUntil(() =>
        {
            Scene.Settle();
            return isTrue();
        }, TimeSpan.FromSeconds(10)));
    }

    internal static string[] Names(InstalledViewModel installed) => [.. installed.Slots.Select(slot => slot.Content.Name)];

    private static InstalledRow RowOf(InstalledViewModel installed, string name) => installed.Slots.Single(slot => slot.Content.Name == name).Content;

    private static string?[] TextsOf(Scene scene) =>
        [.. scene.Window.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text)];
}
