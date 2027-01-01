using ShintView.Core.Services;
using Velopack;
using Velopack.Sources;

namespace ShintView.Windows.Desktop;

public sealed class Updates(UpdateManager manager, Action quit) : IUpdates
{
    private const string Address = "https://github.com/VortexLabs-Arts/ShintView";

    private UpdateInfo? _found;

    public static Updates FromGitHub(Action quit) =>
        new(new UpdateManager(new GithubSource(Address, accessToken: null, prerelease: true)), quit);

    // Without internet, or when GitHub does not answer, there is simply nothing new to show.
    public async Task<string?> FindAsync()
    {
        try
        {
            _found = manager.IsInstalled ? await manager.CheckForUpdatesAsync() : null;
        }
        catch (Exception)
        {
            _found = null;
        }

        return _found?.TargetFullRelease.Version.ToString();
    }

    public async Task<bool> InstallAsync(IProgress<double> progress, CancellationToken refusal)
    {
        if (_found is null)
        {
            return false;
        }

        try
        {
            await manager.DownloadUpdatesAsync(_found, percent => progress.Report(percent), refusal);
            refusal.ThrowIfCancellationRequested();
            manager.WaitExitThenApplyUpdates(_found);
        }
        catch (Exception)
        {
            return false;
        }

        quit();
        return true;
    }
}
