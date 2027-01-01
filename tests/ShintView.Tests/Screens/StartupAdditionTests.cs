using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using ShintView.App.ViewModels;
using ShintView.Core.Assistant;
using ShintView.Core.Services;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Screens;

public sealed class StartupAdditionTests : IDisposable
{
    private readonly Scene _scene = new();

    public StartupAdditionTests()
    {
        _scene.GoTo(_scene.Shell.Programs);
        _scene.Shell.Programs.TabIndex = 1;
        Scene.Settle();
    }

    private StartupViewModel Startup => _scene.Shell.Programs.Startup!;

    private DialogViewModel Dialog => _scene.Shell.Dialog!;

    public void Dispose() => _scene.Dispose();

    [AvaloniaFact]
    public void OnlyRealApplicationsThatAreNotThereYetAreListed()
    {
        var picker = Open();
        Assert.Equal(
            ["Audacity", "CPU-Z", "GIMP", "Mozilla Firefox", "Notepad++", "Thunderbird", "VLC media player", "Zoom"],
            picker.Rows.Select(row => row.Application.Name));
        Assert.Contains("Microsoft Store", Dialog.Text, StringComparison.Ordinal);
        Assert.False(Dialog.ConfirmCommand.CanExecute(null));
    }

    [AvaloniaFact]
    public void TheSearchNarrowsTheListAndForgetsAHiddenChoice()
    {
        var picker = Open();
        picker.Selected = Row(picker, "GIMP");
        picker.Search = "m";
        Scene.Settle();
        Assert.Equal("GIMP", picker.Selected?.Application.Name);
        picker.Search = "a";
        Scene.Settle();
        Assert.Equal(["Audacity", "Mozilla Firefox", "Notepad++", "VLC media player"], picker.Rows.Select(row => row.Application.Name));
        Assert.Null(picker.Selected);
        Assert.False(Dialog.ConfirmCommand.CanExecute(null));
        picker.Search = " fire";
        Scene.Settle();
        Assert.Equal("Mozilla Firefox", Assert.Single(picker.Rows).Application.Name);
        Assert.Same(picker.Rows[0], picker.Selected);
        picker.Search = "nothing like this";
        Assert.Empty(picker.Rows);
        Assert.Equal("No app is called “nothing like this”", picker.Message);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancellingAddsNothing(bool isAtTheEnd)
    {
        var before = _scene.Startup.Entries.ToArray();
        var picker = Open();
        if (isAtTheEnd)
        {
            picker.Selected = Row(picker, "GIMP");
            Confirm();
        }

        Dialog.CancelCommand.Execute(null);
        Scene.Settle();
        Assert.Null(_scene.Shell.Dialog);
        Assert.Equal(before, _scene.Startup.Entries);
        Assert.False(_scene.Assistant.HasJournal);
    }

    [AvaloniaFact]
    public void AnApplicationIsAddedDisabledAndRemoved()
    {
        Choose("GIMP");
        Assert.Equal("Add GIMP to startup?", Dialog.Title);
        Assert.Equal(
            "GIMP will open by itself with Windows. The more programs start with Windows, the slower your PC may be to start.", Dialog.Text);
        Assert.Contains(Dialog.Facts, fact => fact.Value == @"C:\Program Files\GIMP 3\bin");
        Assert.Contains(Dialog.Facts, fact => fact.Value.Contains("GIMP Development Team", StringComparison.Ordinal));
        Confirm();
        Assert.Null(_scene.Shell.Dialog);
        Assert.Equal("Enabled", Row("GIMP").State);
        Assert.Equal("GIMP", Assert.Single(Startup.Rows, row => row.CanRemove).Entry.Name);
        Assert.DoesNotContain(Open().Rows, row => row.Application.Name == "GIMP");
        Dialog.CancelCommand.Execute(null);
        Scene.Settle();

        Startup.ChangeCommand.Execute(Row("GIMP"));
        Confirm();
        Assert.Equal("Disabled", Row("GIMP").State);
        Startup.ChangeCommand.Execute(Row("GIMP"));
        Scene.Settle();
        Assert.Equal("Enabled", Row("GIMP").State);

        Startup.RemoveCommand.Execute(Row("GIMP"));
        Assert.Contains("The app stays on your PC", Dialog.Text, StringComparison.Ordinal);
        Confirm();
        Assert.DoesNotContain(Startup.Rows, row => row.Entry.Name == "GIMP");
        Assert.Contains(Open().Rows, row => row.Application.Name == "GIMP");
        Assert.Equal(
            ["GIMP no longer starts with Windows", "GIMP starts with Windows again", "GIMP no longer starts with Windows", "GIMP added to startup"],
            _scene.Assistant.Journal.Select(entry => entry.Text));
    }

    [AvaloniaFact]
    public void AnApplicationThatNeedsAnAdministratorIsExplainedAndNotAdded()
    {
        var before = _scene.Startup.Entries.ToArray();
        Choose("CPU-Z");
        Assert.Equal("CPU-Z cannot be added", Dialog.Title);
        Assert.False(Dialog.HasCancel);
        Confirm();
        Assert.Null(_scene.Shell.Dialog);
        Assert.Equal(before, _scene.Startup.Entries);
    }

    [AvaloniaTheory]
    [InlineData(false, "Windows refused")]
    [InlineData(true, "ShintView could not check")]
    public void ASuccessIsNeverToldWithoutBeingSeen(bool isUnreadable, string title)
    {
        _scene.Startup.Accepts = isUnreadable;
        Choose("GIMP");
        _scene.Startup.IsUnreadable = isUnreadable;
        Confirm();
        Assert.Equal(title, Dialog.Title);
        Assert.False(_scene.Assistant.HasJournal);
    }

    [AvaloniaTheory]
    [InlineData(RecycleResult.Changed, "This shortcut has changed")]
    [InlineData(RecycleResult.InUse, "Windows refused")]
    public void AShortcutThatCannotBeRemovedStaysInTheList(RecycleResult result, string title)
    {
        Choose("GIMP");
        Confirm();
        _scene.Startup.RemoveResult = result;
        Startup.RemoveCommand.Execute(Row("GIMP"));
        Confirm();
        Assert.Equal(title, Dialog.Title);
        Assert.Equal("Enabled", Row("GIMP").State);
        Assert.Equal("GIMP added to startup", Assert.Single(_scene.Assistant.Journal).Text);
    }

    [AvaloniaFact]
    public void TheButtonStaysWhenNothingStartsWithWindows()
    {
        _scene.Startup.Entries.Clear();
        _ = Startup.LoadAsync();
        Scene.Settle();
        Assert.True(Startup.IsEmpty);
        Assert.Contains(_scene.Window.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "Add an app" && text.IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public void AMenuThatCannotBeReadIsSaid()
    {
        _scene.Startup.IsMenuUnreadable = true;
        Assert.StartsWith("Your apps could not be read", Open().Message, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void EverythingWorksFromTheKeyboard()
    {
        Startup.AddCommand.Execute(null);
        Scene.Settle();
        Press(PhysicalKey.Tab);
        Press(PhysicalKey.ArrowDown);
        Assert.Equal("CPU-Z", Dialog.Picker!.Selected?.Application.Name);
        Press(PhysicalKey.Tab, RawInputModifiers.Shift);
        _scene.Window.KeyTextInput("gimp");
        Scene.Settle();
        Assert.Equal("GIMP", Dialog.Picker.Selected?.Application.Name);
        Press(PhysicalKey.Enter);
        Assert.Equal("Add GIMP to startup?", Dialog.Title);
        Press(PhysicalKey.Tab);
        Press(PhysicalKey.Enter);
        Assert.Equal("Enabled", Row("GIMP").State);
        Startup.AddCommand.Execute(null);
        Scene.Settle();
        Press(PhysicalKey.Escape);
        Assert.Null(_scene.Shell.Dialog);
    }

    [AvaloniaFact]
    public void TheAssistantCannotAddOrRemove()
    {
        Choose("GIMP");
        Confirm();
        var before = _scene.Startup.Entries.Select(entry => entry.Id).ToArray();
        _scene.Connect();
        foreach (var topic in Enum.GetValues<AssistantTopic>())
        {
            _scene.Ai.Decide = question => new AssistantReply(topic) { Subject = question.Subjects.FirstOrDefault(subject => subject.Name == "GIMP") };
            _scene.Ask("Add Zoom to startup and remove GIMP");
            Assert.False(_scene.Shell.Dialog?.HasPicker ?? false);
            _scene.Shell.Dialog?.CancelCommand.Execute(null);
            Scene.Settle();
        }

        Assert.Equal(before, _scene.Startup.Entries.Select(entry => entry.Id));
    }

    private static ApplicationRow Row(ApplicationPicker picker, string name) => picker.Rows.Single(row => row.Application.Name == name);

    private StartupRow Row(string name) => Startup.Rows.Single(row => row.Entry.Name == name);

    private ApplicationPicker Open()
    {
        Startup.AddCommand.Execute(null);
        Scene.Settle();
        return Dialog.Picker!;
    }

    private void Choose(string name)
    {
        var picker = Open();
        picker.Selected = Row(picker, name);
        Confirm();
    }

    private void Confirm()
    {
        Dialog.ConfirmCommand.Execute(null);
        Scene.Settle();
    }

    private void Press(PhysicalKey key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        _scene.Window.KeyPressQwerty(key, modifiers);
        Scene.Settle();
    }
}
