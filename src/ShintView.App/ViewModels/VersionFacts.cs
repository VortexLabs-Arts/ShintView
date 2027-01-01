using ShintView.App.Theme;
using ShintView.Core.Measures;
using ShintView.Core.Programs;
using ShintView.Core.Services;

namespace ShintView.App.ViewModels;

internal static class VersionFacts
{
    public static DialogFact[] Of(FoundItem application, IReadOnlyList<FoundItem> all, IReadOnlyList<ProgramUsage> programs)
    {
        var open = programs.Select(program => ApplicationVersions.OwnerOf(program.Id, all)?.ApplicationId).ToHashSet();
        return
        [
            .. application.Version is null ? (DialogFact[])[] : [new(Texts.Current["sheet.version"], Describe(application))],
            .. ApplicationVersions.OthersOf(application, all)
                .Select(other => new DialogFact(Texts.Current["sheet.version.other"], $"{Describe(other)}\n{other.InstallFolder}")),
        ];

        string Describe(FoundItem item) => open.Contains(item.ApplicationId)
            ? Texts.Current.Format("sheet.version.open", ("version", item.Version!))
            : item.Version!;
    }
}
