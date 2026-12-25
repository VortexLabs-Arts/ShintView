using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using ShintView.App.Theme;
using ShintView.App.ViewModels;
using ShintView.App.Views;
using ShintView.Core.Alerts;
using ShintView.Core.Services;
using ShintView.Core.Settings;
using ShintView.Windows.Desktop;
using ShintView.Windows.Disk;
using ShintView.Windows.Measures;
using ShintView.Windows.Programs;

namespace ShintView.App.Desktop;

[SupportedOSPlatform("windows10.0.17763")]
public sealed class DesktopHost : IDisposable
{
    private static readonly TimeSpan SaveDelay = TimeSpan.FromMilliseconds(400);

    private readonly IClassicDesktopStyleApplicationLifetime _lifetime;
    private readonly SettingsFile _file = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ShintView", "settings.json"));

    private readonly DispatcherTimer _saving;
    private readonly SystemMeter _meter = new();
    private readonly Preferences _preferences;
    private readonly ShellViewModel _shell;
    private readonly PcWatcher _watcher;
    private readonly NotificationIcon _tray;
    private MainWindow? _window;

    public DesktopHost(IClassicDesktopStyleApplicationLifetime lifetime, SingleInstance instance)
    {
        _lifetime = lifetime;
        var loaded = _file.Load();
        Texts.Current.Use(loaded.Settings.Language);
        _preferences = new Preferences(loaded.Settings);
        _shell = new ShellViewModel(_preferences, new AppServices(
            new ProgramCloser(_meter.Programs), new WindowsDisk(), new SoundPlayer(LoadSound), new ProgramIcons()));
        _shell.Settings.WasRepaired = loaded.WasRepaired;

        _saving = new DispatcherTimer(SaveDelay, DispatcherPriority.Background, (_, _) => Save()) { IsEnabled = false };
        _preferences.PropertyChanged += (_, change) => OnPreferenceChanged(change.PropertyName);
        Texts.Current.PropertyChanged += (_, _) => _saving.Start();
        ApplyAppearance();
        WindowsPreferences.StartWithWindows(_preferences.StartsWithWindows);

        var widget = new WidgetViewModel(_preferences.Widget, _preferences.Thresholds);
        _tray = new NotificationIcon(BuildMenu);
        _tray.Opened += OpenWindow;
        _watcher = new PcWatcher(_meter, _shell, widget);
        _watcher.Judged += (snapshot, verdict) =>
            _tray.SetTooltip($"ShintView\n{DiagnosisText.From(verdict.Main, snapshot).Title}");
        _watcher.Start();

        instance.WhenStartedAgain(() => Dispatcher.UIThread.Post(OpenWindow));
        if (!_preferences.HasFinishedWelcome || lifetime.Args?.Contains(WindowsPreferences.BackgroundArgument) != true)
        {
            OpenWindow();
        }
    }

    public void Dispose()
    {
        _watcher.Dispose();
        _tray.Dispose();
        _meter.Dispose();
        Save();
    }

    private static byte[] LoadSound(AlertSound sound)
    {
        using var file = AssetLoader.Open(new Uri($"avares://ShintView/Assets/Sounds/{sound}.wav"));
        using var copy = new MemoryStream();
        file.CopyTo(copy);
        return copy.ToArray();
    }

    private void OnPreferenceChanged(string? name)
    {
        _saving.Start();
        switch (name)
        {
            case nameof(Preferences.Appearance):
                ApplyAppearance();
                break;
            case nameof(Preferences.StartsWithWindows):
                WindowsPreferences.StartWithWindows(_preferences.StartsWithWindows);
                break;
        }
    }

    private void Save()
    {
        _saving.Stop();
        _file.Save(_preferences.ToSettings());
    }

    private void ApplyAppearance() => Application.Current!.RequestedThemeVariant = _preferences.Appearance switch
    {
        Appearance.Light => ThemeVariant.Light,
        Appearance.Dark => ThemeVariant.Dark,
        _ => ThemeVariant.Default,
    };

    private void OpenWindow()
    {
        if (_window is null)
        {
            _window = new MainWindow { DataContext = _shell, WindowStartupLocation = WindowStartupLocation.CenterScreen };
            if (_window.Screens.Primary is { } screen)
            {
                _window.FitInto(screen.WorkingArea.Size.ToSize(screen.Scaling));
            }

            _window.Classes.Set("motion", WindowsPreferences.WantsAnimations());
            _window.Closed += (_, _) =>
            {
                _window = null;
                _watcher.IsWindowOpen = false;
            };
            _watcher.IsWindowOpen = true;
            _window.Show();
        }

        if (_window.WindowState == WindowState.Minimized)
        {
            _window.WindowState = WindowState.Normal;
        }

        _window.Activate();
    }

    private IReadOnlyList<TrayItem> BuildMenu() =>
    [
        new(Texts.Current["tray.open"], OpenWindow),
        new(Texts.Current["tray.quit"], () => _lifetime.Shutdown(), StartsGroup: true),
    ];
}
