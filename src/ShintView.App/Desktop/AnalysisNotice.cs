using ShintView.App.Theme;
using ShintView.App.ViewModels;

namespace ShintView.App.Desktop;

public sealed class AnalysisNotice(ComponentsViewModel components, Preferences preferences, Func<bool> isInFront, Action<string, string> notify)
{
    public void Tell(AnalysisNews news)
    {
        if (preferences.IsQuietNow())
        {
            return;
        }

        if (news == AnalysisNews.Unchanged)
        {
            notify(Texts.Current["nav.components"], Texts.Current["components.unchanged"]);
        }
        else if (!isInFront())
        {
            notify(Texts.Current["components.finished"], components.Headline);
        }
    }
}
