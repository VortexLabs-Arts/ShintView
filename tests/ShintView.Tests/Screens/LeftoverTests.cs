using Avalonia.Headless.XUnit;
using ShintView.App.ViewModels;
using ShintView.Core.Services;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Screens;

public sealed class LeftoverTests
{
    [AvaloniaFact]
    public void NothingIsOfferedWhileTheApplicationIsInstalled()
    {
        using var scene = new Scene();
        Uninstall(scene, isGone: false);
        Assert.Null(scene.Shell.Dialog);
    }

    [AvaloniaFact]
    public void NothingIsCheckedAndOnlyTheChosenFolderGoes()
    {
        using var scene = new Scene();
        var dialog = Search(scene);
        Assert.All(dialog.Choices, choice => Assert.False(choice.IsChecked));
        Assert.False(dialog.ConfirmCommand.CanExecute(null));
        Assert.Equal((null, true), (dialog.Choices[0].Warning, dialog.Choices[1].Warning is not null));
        Assert.Equal("Exactly the name of the application.", dialog.Choices[0].Reason);
        dialog.Choices[0].IsChecked = true;
        Confirm(scene);
        Assert.Equal([@"C:\Users\Camille\AppData\Roaming\Discord"], scene.Disk.Recycled);
        Assert.Equal("Folders moved to the Recycle Bin: 1", scene.Shell.Dialog!.Title);
    }

    [AvaloniaFact]
    public void RefusingMovesNothing()
    {
        using var scene = new Scene();
        Uninstall(scene, isGone: true);
        scene.Shell.Dialog!.CancelCommand.Execute(null);
        Scene.Settle();
        Assert.Null(scene.Shell.Dialog);

        Search(scene).CancelCommand.Execute(null);
        Scene.Settle();
        Assert.Empty(scene.Disk.Recycled);
    }

    [AvaloniaFact]
    public void AnApplicationInstalledAgainMeanwhileLosesNothing()
    {
        using var scene = new Scene();
        var dialog = Search(scene);
        dialog.Choices[0].IsChecked = true;
        scene.Disk.Leftovers.Clear();
        Confirm(scene);
        Assert.Empty(scene.Disk.Recycled);
        Assert.Equal("Folders moved to the Recycle Bin: 0", scene.Shell.Dialog!.Title);
        Assert.Contains(@"Roaming\Discord", scene.Shell.Dialog.Text, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void ARefusalOfTheBinIsExplained()
    {
        using var scene = new Scene();
        var dialog = Search(scene);
        dialog.Choices[1].IsChecked = true;
        scene.Disk.RecycleResult = RecycleResult.InUse;
        Confirm(scene);
        Assert.DoesNotContain("You can still take them back", scene.Shell.Dialog!.Text, StringComparison.Ordinal);
        Assert.Contains(@"LocalLow\Discord", scene.Shell.Dialog.Text, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void FindingNothingIsSaid()
    {
        using var scene = new Scene();
        scene.Disk.Leftovers.Clear();
        Assert.Equal("No sure leftover found", Search(scene).Title);
    }

    internal static DialogViewModel Search(Scene scene)
    {
        Uninstall(scene, isGone: true);
        Confirm(scene);
        return scene.Shell.Dialog!;
    }

    private static void Uninstall(Scene scene, bool isGone)
    {
        scene.GoTo(scene.Shell.Programs);
        scene.Shell.Programs.TabIndex = 2;
        scene.Disk.NoLongerInstalled.Clear();
        Scene.Settle();
        var row = scene.Shell.Programs.Installed.Slots.Single(slot => slot.Content.Name == "Discord").Content;
        scene.Shell.Programs.Installed.UninstallCommand.Execute(row);
        Scene.Settle();
        if (isGone)
        {
            scene.Disk.NoLongerInstalled.Add("Discord");
        }

        Confirm(scene);
    }

    private static void Confirm(Scene scene)
    {
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
    }
}
