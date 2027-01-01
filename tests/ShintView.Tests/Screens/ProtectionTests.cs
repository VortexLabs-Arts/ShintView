using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using ShintView.App.ViewModels;
using ShintView.Core.Assistant;
using ShintView.Core.Disk;
using ShintView.Core.Services;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Screens;

public sealed class ProtectionTests
{
    private const string Reason = "Discord, an installed application, is here. Uninstall it to free this space.";

    [AvaloniaFact]
    public void AnInstalledApplicationIsProtectedInTheSearchAndLeadsToItsUninstaller()
    {
        using var scene = Searched("discord");
        var disk = scene.Shell.Disk;
        Assert.Equal(3, disk.Found.Count);
        Assert.All(disk.Found, row => Assert.Equal((true, false, Reason), (row.IsLocked, row.CanRecycle, row.LockReason)));

        var flyout = OpenLock(scene, disk.Found[0]);
        var see = Assert.Single(flyout.GetVisualDescendants().OfType<Button>(), button => button.IsEffectivelyVisible);
        Assert.Contains(flyout.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == Reason);
        see.Command!.Execute(see.CommandParameter);
        Scene.Settle();
        Assert.Same(scene.Shell.Programs, scene.Shell.Current.Page);
        Assert.True(scene.Shell.Programs.ShowsInstalled);
        Assert.Equal(["Discord"], InstalledTabTests.Names(scene.Shell.Programs.Installed));
    }

    [AvaloniaFact]
    public void TheMapAlsoExplainsWhyAnApplicationStays()
    {
        using var scene = new Scene();
        scene.ScanDisk();
        var disk = scene.Shell.Disk;
        disk.Selected = SampleDisk.Find(SampleDisk.Tree, "Users", "Camille", "AppData", "Local", "Discord");
        Assert.Equal((true, true, "Do not delete.", Reason), (disk.Selection!.IsLocked, disk.Selection.IsInstalled, disk.Selection.Advice, disk.Selection.AdviceReason));
        disk.Selected = SampleDisk.Find(SampleDisk.Tree, "Windows");
        Assert.Equal((true, false), (disk.Selection!.IsLocked, disk.Selection.IsInstalled));
        disk.Selected = SampleDisk.Find(SampleDisk.Tree, "Users", "Camille", "Downloads", "Sauvegarde telephone.zip");
        Assert.False(disk.Selection!.IsLocked);
    }

    [AvaloniaFact]
    public void AnApplicationInstalledSinceTheAnalysisIsProtectedToo()
    {
        using var scene = new Scene();
        scene.Disk.Places = ProtectedPlaces.None;
        scene.ScanDisk();
        var disk = scene.Shell.Disk;
        disk.Search = "discord.exe";
        SortTests.WaitForSearch(scene);
        Assert.True(disk.Found[0].CanRecycle);

        scene.Disk.Places = new ProtectedPlaces([new(@"C:\Users\Camille\AppData\Local\Discord", "Discord", IsProven: true)], [], [], []);
        scene.Disk.RecycleResult = RecycleResult.Locked;
        disk.RecycleFoundCommand.Execute(disk.Found[0]);
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
        Assert.Equal(Reason, scene.Shell.Dialog!.Text);
        scene.Shell.Dialog.ConfirmCommand.Execute(null);
        Assert.True(disk.Found[0].IsLocked);

        scene.Disk.Places = ProtectedPlaces.None;
        _ = disk.RefreshPlaceAsync();
        Scene.Settle();
        Assert.True(disk.Found[0].CanRecycle);
    }

    [AvaloniaFact]
    public async Task TheAssistantNeverMovesAnInstalledApplication()
    {
        using var scene = Searched("discord.exe");
        var disk = scene.Shell.Disk;
        var item = disk.Found[0].Item;
        Assert.True(disk.IsLocked(item));
        Assert.Empty(await disk.RecycleAsync([item]));
        Assert.Empty(scene.Disk.Recycled);

        var assistant = scene.Connect();
        scene.Ai.Reply = new AssistantReply(AssistantTopic.Recycle) { Files = new FileSearch(null, IsOld: false, "discord") };
        scene.Ask("Move discord to the recycle bin");
        Assert.Null(assistant.Answer!.MainAction);
        Assert.Empty(assistant.Answer.Rows);

        scene.Disk.Places = ProtectedPlaces.None;
        await disk.RefreshPlaceAsync();
        scene.Ask("Move discord to the recycle bin");
        Assert.Equal(2, assistant.Answer!.Rows.Count);
        Assert.NotNull(assistant.Answer.MainAction);
    }

    internal static Control OpenLock(Scene scene, FoundRow row)
    {
        Scene.Settle();
        var button = scene.Window.GetVisualDescendants().OfType<Button>()
            .First(button => button is { IsEffectivelyVisible: true, Flyout: not null } && Equals(button.DataContext, row));
        button.Focus();
        scene.Window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        scene.Window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Scene.Settle();
        var flyout = Assert.IsType<Flyout>(button.Flyout);
        Assert.True(flyout.IsOpen);
        return Assert.IsAssignableFrom<Control>(flyout.Content);
    }

    private static Scene Searched(string name)
    {
        var scene = new Scene();
        scene.ScanDisk();
        scene.Shell.Disk.Search = name;
        SortTests.WaitForSearch(scene);
        return scene;
    }
}
