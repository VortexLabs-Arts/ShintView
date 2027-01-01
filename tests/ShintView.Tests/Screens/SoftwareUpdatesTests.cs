using Avalonia.Headless.XUnit;
using ShintView.App.ViewModels;
using ShintView.Core.Programs;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Screens;

public sealed class SoftwareUpdatesTests
{
    [AvaloniaFact]
    public void NothingIsSearchedWithoutAClick()
    {
        using var scene = new Scene();
        var page = Open(scene);
        Assert.Equal(0, scene.Software.Searches);
        Assert.Contains("uses the internet", page.Message, StringComparison.Ordinal);
        page.SearchCommand.Execute(null);
        Scene.Settle();
        Assert.Equal(1, scene.Software.Searches);
        Assert.Equal("7-Zip 23.01 (x64), From 23.01 to 24.09", page.Rows[0].ToString());
        Assert.Empty(scene.Software.Installed);
    }

    [AvaloniaTheory]
    [InlineData(SoftwareSearchResult.NoTool, "winget is not on this PC")]
    [InlineData(SoftwareSearchResult.Failed, "The search failed")]
    [InlineData(SoftwareSearchResult.Done, "No update found")]
    public void AMissingToolOrAFailureIsSaidSimply(SoftwareSearchResult result, string title)
    {
        using var scene = new Scene();
        scene.Software.Answer = new SoftwareSearch(result, []);
        var page = Search(scene);
        Assert.Equal((title, true), (page.Title, page.IsEmpty));
        Assert.True(page.SearchCommand.CanExecute(null));
    }

    [AvaloniaFact]
    public void OneSoftwareIsOnlyUpdatedAfterTheConfirmation()
    {
        using var scene = new Scene();
        var page = Search(scene);
        page.UpdateCommand.Execute(page.Rows[0]);
        Scene.Settle();
        Assert.Equal(["23.01", "24.09"], scene.Shell.Dialog!.Facts.Select(fact => fact.Value));
        scene.Shell.Dialog.CancelCommand.Execute(null);
        Scene.Settle();
        Assert.Empty(scene.Software.Installed);

        page.UpdateCommand.Execute(page.Rows[0]);
        Scene.Settle();
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
        Assert.Equal(["7zip.7zip"], scene.Software.Installed);
        Assert.Equal("Updated", page.Rows[0].Status);
        Assert.False(page.Rows[0].CanUpdate);
    }

    [AvaloniaFact]
    public void UpdatingEverythingShowsTheListFirst()
    {
        using var scene = new Scene();
        scene.Software.Outcomes["Mozilla.Firefox"] = SoftwareOutcome.InUse;
        var page = Search(scene);
        page.UpdateAllCommand.Execute(null);
        Scene.Settle();
        var dialog = scene.Shell.Dialog!;
        Assert.Equal("5 of 5 checked", dialog.ChoiceTotal);
        Assert.Empty(scene.Software.Installed);
        dialog.Choices[0].IsChecked = false;
        dialog.ConfirmCommand.Execute(null);
        Scene.Settle();
        Assert.Equal(4, scene.Software.Installed.Count);
        Assert.DoesNotContain("7zip.7zip", scene.Software.Installed);
        var firefox = page.Rows.Single(row => row.Update.Id == "Mozilla.Firefox");
        Assert.Equal(("The software is open. Close it, then try again.", true), (firefox.Status, firefox.CanUpdate));
    }

    [AvaloniaFact]
    public void StoppingKeepsTheCurrentUpdateAndLeavesTheOthers()
    {
        using var scene = new Scene();
        var page = Search(scene);
        scene.Software.Gate = new TaskCompletionSource();
        page.UpdateAllCommand.Execute(null);
        Scene.Settle();
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
        Assert.True(page.IsUpdating);
        Assert.Equal("Update 1 of 5: 7-Zip 23.01 (x64)", page.ProgressText);
        Assert.False(page.SearchCommand.CanExecute(null));
        page.StopCommand.Execute(null);
        scene.Software.Gate.SetResult();
        Scene.Settle();
        Assert.False(page.IsUpdating);
        Assert.Single(scene.Software.Installed);
        Assert.All(page.Rows.Skip(1), row => Assert.Equal(UpdateStage.Offered, row.Stage));
    }

    private static SoftwareUpdatesViewModel Open(Scene scene)
    {
        scene.GoTo(scene.Shell.Programs);
        scene.Shell.Programs.TabIndex = 3;
        Scene.Settle();
        return scene.Shell.Programs.Software!;
    }

    private static SoftwareUpdatesViewModel Search(Scene scene)
    {
        var page = Open(scene);
        page.SearchCommand.Execute(null);
        Scene.Settle();
        return page;
    }
}
