using System.Globalization;
using System.Management;
using System.Runtime.InteropServices;
using ShintView.Core.Hardware;
using ShintView.Core.Past;
using ShintView.Core.Programs;
using Windows.Win32.Foundation;
using Windows.Win32.System.UpdateAgent;

namespace ShintView.Windows.Hardware;

internal static class WindowsUpdates
{
    private const string VirusDefinitions = "e0789628-ce08-4437-be74-2495b842f43b";
    private const string VirusDefinitionsNumber = "2267602";
    private const string Store = "855e8a7c-ecb4-4ca3-b045-1dfa50104289";
    private const string DriverTitle = " Driver Update (";
    private const int FirstRealYear = 2000;
    private const int HistoryPage = 50;

    public static UpdatePart? ReadRestart() =>
        Create<ISystemInformation>("Microsoft.Update.SystemInfo") is { } agent ? new UpdatePart(agent.RebootRequired) : null;

    public static InstalledUpdatesPart ReadInstalled()
    {
        using var search = new ManagementObjectSearcher(@"root\cimv2", "SELECT InstalledOn FROM Win32_QuickFixEngineering");
        using var found = search.Get();
        DateOnly? last = null;
        foreach (var update in found)
        {
            using (update)
            {
                // Windows writes this date the American way in every language.
                if (DateOnly.TryParseExact(update["InstalledOn"] as string, "M/d/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
                    && !(day < last))
                {
                    last = day;
                }
            }
        }

        return new InstalledUpdatesPart(last);
    }

    /// <summary>Reads what Windows already knows. Nothing is searched on the internet, and the daily files of Microsoft Defender are left out.</summary>
    public static WaitingUpdatesPart? ReadWaiting()
    {
        if (Create<IUpdateSession>("Microsoft.Update.Session")?.CreateUpdateSearcher() is not { } searcher)
        {
            return null;
        }

        searcher.Online = false;
        var criteria = (BSTR)Marshal.StringToBSTR("IsInstalled=0 and IsHidden=0 and BrowseOnly=0 and Type='Software'");
        try
        {
            var result = searcher.Search(criteria);
            return result.ResultCode == OperationResultCode.orcSucceeded
                ? new WaitingUpdatesPart(Count(result.Updates), LastSearch())
                : null;
        }
        finally
        {
            Marshal.FreeBSTR(criteria);
        }
    }

    /// <summary>The updates that Windows itself wrote down, the latest first. Applications of the Store and daily virus definitions are left out.</summary>
    public static IReadOnlyList<PcChange> ReadHistory(DateTime since)
    {
        var found = new List<PcChange>();
        if (Create<IUpdateSession>("Microsoft.Update.Session")?.CreateUpdateSearcher() is not { } searcher)
        {
            return found;
        }

        var total = searcher.GetTotalHistoryCount();
        for (var start = 0; start < total; start += HistoryPage)
        {
            var page = searcher.QueryHistory(start, Math.Min(HistoryPage, total - start));
            for (var at = 0; at < page.Count; at++)
            {
                var entry = page.get_Item(at);
                var time = DateTime.SpecifyKind(DateTime.FromOADate(entry.Date), DateTimeKind.Utc).ToLocalTime();
                if (time < since)
                {
                    return found;
                }

                var title = TextOf(entry.Title);
                if (entry.Operation == UpdateOperation.uoInstallation
                    && entry.ResultCode is (OperationResultCode.orcSucceeded or OperationResultCode.orcSucceededWithErrors)
                    && !title.Contains(VirusDefinitionsNumber, StringComparison.Ordinal)
                    && !TextOf(entry.ServiceID).Equals(Store, StringComparison.OrdinalIgnoreCase))
                {
                    // Windows writes the title of a driver in English in every language.
                    var kind = title.Contains(DriverTitle, StringComparison.Ordinal) ? ChangeKind.Driver : ChangeKind.WindowsUpdate;
                    found.Add(new PcChange(time, kind, kind == ChangeKind.Driver ? ChangeAction.AddedOrUpdated : ChangeAction.Added, PlainName.Of(title)));
                }
            }
        }

        return found;
    }

    private static string TextOf(BSTR text)
    {
        var copy = text.ToString();
        Marshal.FreeBSTR(text);
        return copy;
    }

    private static int Count(IUpdateCollection updates)
    {
        var count = 0;
        for (var at = 0; at < updates.Count; at++)
        {
            count += IsForVirusDefinitions(updates.get_Item(at).Categories) ? 0 : 1;
        }

        return count;
    }

    private static bool IsForVirusDefinitions(ICategoryCollection categories)
    {
        for (var at = 0; at < categories.Count; at++)
        {
            if (string.Equals(TextOf(categories.get_Item(at).CategoryID), VirusDefinitions, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static DateOnly? LastSearch() =>
        Create<IAutomaticUpdates2>("Microsoft.Update.AutoUpdate")?.Results.LastSearchSuccessDate is DateTime { Year: >= FirstRealYear } date
            ? DateOnly.FromDateTime(DateTime.SpecifyKind(date, DateTimeKind.Utc).ToLocalTime())
            : null;

    private static T? Create<T>(string name)
        where T : class => Type.GetTypeFromProgID(name) is { } kind ? Activator.CreateInstance(kind) as T : null;
}
