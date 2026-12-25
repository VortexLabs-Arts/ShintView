using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.Core.Services;

namespace ShintView.App.ViewModels;

public sealed partial class UpdateViewModel : PageViewModel
{
    private readonly Preferences _preferences;
    private readonly IUpdates _updates;

    public UpdateViewModel(Preferences preferences, IUpdates updates)
    {
        _preferences = preferences;
        _updates = updates;
        preferences.PropertyChanged += async (_, change) =>
        {
            if (change.PropertyName == nameof(Preferences.LooksForUpdates))
            {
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
        if (!IsInstalling)
        {
            var version = _preferences.LooksForUpdates ? await _updates.FindAsync() : null;
            HasFailed &= version == Version;
            Version = version;
        }
    }

    [RelayCommand]
    private async Task InstallAsync()
    {
        HasFailed = false;
        IsInstalling = true;
        Progress = 0;
        HasFailed = !await _updates.InstallAsync(new Progress<double>(percent => Progress = percent));
        IsInstalling = false;
    }
}
