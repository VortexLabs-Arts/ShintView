using System.Diagnostics;
using CommunityToolkit.Mvvm.Input;
using ShintView.App.Theme;
using ShintView.Core.Disk;
using ShintView.Core.Languages;
using ShintView.Core.Services;

namespace ShintView.App.ViewModels;

/// <summary>Waits for the end of an uninstallation, then offers to look for what it left.</summary>
public sealed class LeftoverSearch(
    IDiskActions actions, Func<DialogViewModel, Task<bool>> ask, Func<Leftover, Task<RecycleResult>> recycle, Action<bool> tellSearching, TimeProvider clock)
{
    private const int Looks = 200;
    private static readonly TimeSpan Pace = TimeSpan.FromSeconds(3);

    private static Localizer Text => Texts.Current;

    public async Task FollowAsync(FoundItem application)
    {
        try
        {
            if (await IsGoneAsync(application) && await ask(new DialogViewModel(
                Text.Format("leftovers.ask.title", ("name", application.Name)), Text["leftovers.ask.text"], Text["leftovers.ask.confirm"], Text["leftovers.ask.cancel"])))
            {
                await OfferAsync(application);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            Trace.TraceWarning("The leftovers were not searched: {0}", error.Message);
            await TellAsync(Text["leftovers.failed.title"], Text["leftovers.failed.text"]);
        }
    }

    private async Task<bool> IsGoneAsync(FoundItem application)
    {
        for (var look = 0; look < Looks; look++)
        {
            if (!(await actions.FindInstalledAsync()).Contains(application.ApplicationId ?? ""))
            {
                return true;
            }

            await Task.Delay(Pace, clock);
        }

        return false;
    }

    private async Task<IReadOnlyList<Leftover>> FindAsync(FoundItem application)
    {
        tellSearching(true);
        try
        {
            return await actions.FindLeftoversAsync(application);
        }
        finally
        {
            tellSearching(false);
        }
    }

    private async Task OfferAsync(FoundItem application)
    {
        var found = await FindAsync(application);
        if (found.Count == 0)
        {
            await TellAsync(Text["leftovers.none.title"], Text["leftovers.none.text"]);
            return;
        }

        DialogChoice[] choices =
        [
            .. found.Select(leftover => new DialogChoice(Path.GetFileName(leftover.Path), leftover.Path, leftover.Size, isChecked: false)
            {
                Reason = Text[leftover.Link switch
                {
                    LeftoverLink.InstallFolder => "leftovers.link.installed",
                    LeftoverLink.SameName => "leftovers.link.name",
                    _ => "leftovers.link.publisher",
                }],
                Show = new RelayCommand(() => actions.ShowInFolder(leftover.Path)),
                Warning = leftover.MayHoldFiles ? Text["leftovers.files"] : null,
            }),
        ];
        if (!await ask(new DialogViewModel(
            Text.Format("leftovers.title", ("name", application.Name)), Text["leftovers.text"], Text["recycle.confirm"], Text["dialog.cancel"])
        {
            Choices = choices,
        }))
        {
            return;
        }

        // The application may have come back while the question was open.
        var still = (await FindAsync(application)).Select(leftover => leftover.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var moved = 0;
        var kept = new List<string>();
        foreach (var leftover in found.Where((_, index) => choices[index].IsChecked))
        {
            var result = still.Contains(leftover.Path) ? await recycle(leftover) : RecycleResult.Changed;
            if (result == RecycleResult.Done)
            {
                moved++;
            }
            else
            {
                kept.Add($"{leftover.Path}\n{Text[DiskViewModel.RefusalKey(result)]}");
            }
        }

        await TellAsync(
            Text.Format("leftovers.done.title", ("count", Texts.Format.Count(moved))),
            string.Join("\n\n", [.. moved > 0 ? [Text["leftovers.done.text"]] : (string[])[], .. kept]));
    }

    private Task<bool> TellAsync(string title, string text) => ask(new DialogViewModel(title, text, Text["dialog.understood"]));
}
