using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.Core.Services;

namespace ShintView.App.ViewModels;

public sealed partial class UpdateViewModel : PageViewModel
{
    private readonly Preferences _preferences;
    private readonly IUpdates _updates;
    private CancellationTokenSource? _installation;

    public UpdateViewModel(Preferences preferences, IUpdates updates)
    {
        _preferences = preferences;
        _updates = updates;
        preferences.PropertyChanged += async (_, change) =>
        {
            if (change.PropertyName == nameof(Preferences.LooksForUpdates))
            {
                if (!preferences.LooksForUpdates)
                {
                    _installation?.Cancel();
                }

                await LookAsync();
            }
        };
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsVisible), nameof(Message))]
    public partial string? Version { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Message))]
    public partial double Progress { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Message))]
    public partial bool IsInstalling { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Message))]
    public partial bool HasFailed { get; private set; }

    public bool IsVisible => Version is not null;

    public string Message =>
        IsInstalling ? Text.Format("update.progress", ("percent", Format.Percent(Progress)))
        : HasFailed ? Text["update.failed"]
        : Text.Format("update.found", ("version", Version ?? ""));

    public async Task LookAsync()
    {
        if (IsInstalling)
        {
            return;
        }

        var found = _preferences.LooksForUpdates ? await _updates.FindAsync() : null;
        if (!IsInstalling)
        {
            var version = _preferences.LooksForUpdates ? found : null;
            HasFailed &= version == Version;
            Version = version;
        }
    }

    [RelayCommand]
    private async Task InstallAsync()
    {
        if (!_preferences.LooksForUpdates)
        {
            return;
        }

        using var installation = new CancellationTokenSource();
        _installation = installation;
        HasFailed = false;
        IsInstalling = true;
        Progress = 0;
        var isInstalled = await _updates.InstallAsync(new Progress<double>(percent => Progress = percent), installation.Token);
        _installation = null;
        IsInstalling = false;
        HasFailed = !isInstalled && !installation.IsCancellationRequested;
        Version = _preferences.LooksForUpdates ? Version : null;
    }
}
