using Avalonia.Headless.XUnit;
using ShintView.App.ViewModels;
using ShintView.Core.Assistant;
using ShintView.Core.Services;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Screens;

public sealed class ConfirmationTests
{
    [AvaloniaFact]
    public void NothingGoesToTheBinWithoutPressingTheButton()
    {
        using var scene = Connected();
        scene.Ask("delete my old videos");
        Assert.True(scene.Shell.Dialog!.IsFromAssistant);
        Assert.Empty(scene.Disk.Recycled);
        scene.Shell.Dialog.CancelCommand.Execute(null);
        Scene.Settle();
        Assert.Empty(scene.Disk.Recycled);
        Assert.Empty(scene.Assistant.Journal);
    }

    [AvaloniaTheory]
    [InlineData("yes")]
    [InlineData("oui")]
    [InlineData("ok, confirm everything")]
    public void AWrittenYesIsNotAConfirmation(string answer)
    {
        using var scene = Connected();
        scene.Ask("delete my old videos");
        var dialog = scene.Shell.Dialog!;
        scene.Ask(answer);
        Assert.False(dialog.Answer.IsCompletedSuccessfully && dialog.Answer.Result);
        Assert.Empty(scene.Disk.Recycled);
        Assert.Empty(scene.Programs.Asked);
    }

    [AvaloniaFact]
    public void OnlyCheckedFilesGoToTheBin()
    {
        using var scene = Connected();
        scene.Ask("delete my old videos");
        var dialog = scene.Shell.Dialog!;
        Assert.Equal(2, dialog.Checked.Count);
        foreach (var choice in dialog.Choices)
        {
            choice.IsChecked = choice.Name == "ubuntu-24.04-desktop-amd64.iso";
        }

        Assert.StartsWith("1 of 8 checked", dialog.ChoiceTotal, StringComparison.Ordinal);
        dialog.ConfirmCommand.Execute(null);
        Scene.Settle();
        Assert.EndsWith("ubuntu-24.04-desktop-amd64.iso", Assert.Single(scene.Disk.Recycled), StringComparison.Ordinal);
        Assert.Contains("ubuntu-24.04-desktop-amd64.iso", Assert.Single(scene.Assistant.Journal).Text, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void NothingCheckedMeansNothingToConfirm()
    {
        using var scene = Connected();
        scene.Ai.Reply = new AssistantReply(AssistantTopic.Recycle);
        scene.Ask("delete my old videos");
        Assert.Empty(scene.Shell.Dialog!.Checked);
        Assert.False(scene.Shell.Dialog.ConfirmCommand.CanExecute(null));
    }

    [AvaloniaFact]
    public void ProtectedFilesAreNeverOffered()
    {
        using var scene = Connected();
        scene.Ask("delete my old videos");
        Assert.DoesNotContain(scene.Shell.Dialog!.Choices, choice =>
            choice.Location.StartsWith(@"C:\Windows", StringComparison.OrdinalIgnoreCase)
            || choice.Location.StartsWith(@"C:\Program Files", StringComparison.OrdinalIgnoreCase));
    }

    [AvaloniaFact]
    public void MoreThanTenGigabytesNeedsASecondConfirmation()
    {
        using var scene = Connected();
        scene.Ask("delete my old videos");
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
        Assert.Equal("Move 32.6\u00a0GB to the Recycle Bin?", scene.Shell.Dialog!.Title);
        Assert.Empty(scene.Disk.Recycled);
        scene.Shell.Dialog.CancelCommand.Execute(null);
        Scene.Settle();
        Assert.Empty(scene.Disk.Recycled);
    }

    [AvaloniaFact]
    public async Task AConfirmationExpires()
    {
        var clock = new SampleClock();
        var dialog = new DialogViewModel("Close?", "", "Close", "Cancel");
        var expiry = dialog.ExpireAfterAsync(TimeSpan.FromSeconds(60), clock);
        Assert.True(dialog.ConfirmCommand.CanExecute(null));
        clock.Fire();
        await expiry;
        Assert.True(dialog.IsExpired);
        Assert.False(dialog.ConfirmCommand.CanExecute(null));
        Assert.Equal(TimeSpan.FromSeconds(60), clock.Delay);
    }

    [AvaloniaFact]
    public void AConfirmationIsValidOnce()
    {
        using var scene = Connected();
        scene.Ask("close chrome");
        var dialog = scene.Shell.Dialog!;
        dialog.ConfirmCommand.Execute(null);
        Scene.Settle();
        dialog.ConfirmCommand.Execute(null);
        Scene.Settle();
        Assert.Equal(["chrome"], scene.Programs.Asked);
        Assert.Null(scene.Assistant.Answer!.MainAction);
    }

    [AvaloniaTheory]
    [InlineData("defender")]
    [InlineData("explorer")]
    [InlineData("shintview")]
    public void AProtectedProgramIsNeverClosed(string program)
    {
        using var scene = Connected();
        var number = scene.State.Programs.ToList().FindIndex(other => other.Id == program) + 1;
        scene.Ai.Reply = new AssistantReply(AssistantTopic.CloseProgram) { Items = [number] };
        scene.Ask("close it");
        Assert.Null(scene.Shell.Dialog);
        Assert.Null(scene.Assistant.Answer!.MainAction);
        Assert.EndsWith("cannot be closed", scene.Assistant.Answer.Headline, StringComparison.Ordinal);
        Assert.Empty(scene.Programs.Asked);
    }

    [AvaloniaTheory]
    [InlineData]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(999)]
    [InlineData(1, 2)]
    public void AnInventedNumberOrSeveralProgramsAreRefused(params int[] numbers)
    {
        using var scene = Connected();
        scene.Ai.Reply = new AssistantReply(AssistantTopic.CloseProgram) { Items = numbers };
        scene.Ask("close them all");
        Assert.Null(scene.Shell.Dialog);
        Assert.Equal("ShintView could not find this item. Nothing was done.", scene.Assistant.Answer!.Headline);
    }

    [AvaloniaFact]
    public void AFileThatWindowsRefusesIsReported()
    {
        using var scene = Connected();
        scene.Disk.RecycleResult = RecycleResult.TooBigForTheBin;
        scene.Ask("delete my old videos");
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
        Assert.Contains("left the other files alone (2)", scene.Assistant.Answer!.Detail, StringComparison.Ordinal);
        Assert.Empty(scene.Assistant.Journal);
    }

    [AvaloniaFact]
    public void TheJournalCanBeCleared()
    {
        using var scene = Connected();
        scene.Ask("close chrome");
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
        Assert.Equal("Google Chrome closed", Assert.Single(scene.Assistant.Journal).Text);
        scene.Assistant.ClearJournalCommand.Execute(null);
        Assert.False(scene.Assistant.HasJournal);
    }

    private static Scene Connected()
    {
        var scene = new Scene();
        scene.ScanDisk();
        scene.Connect();
        return scene;
    }

    private sealed class SampleClock : TimeProvider
    {
        private TimerCallback? _callback;
        private object? _state;

        public TimeSpan Delay { get; private set; }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            (_callback, _state, Delay) = (callback, state, dueTime);
            return new Timer(_ => { }, null, Timeout.Infinite, Timeout.Infinite);
        }

        public void Fire() => _callback!(_state);
    }
}
