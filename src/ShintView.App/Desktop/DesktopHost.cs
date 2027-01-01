using System.Diagnostics;
using System.Reflection;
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
using ShintView.Core.Assistant;
using ShintView.Core.Hardware;
using ShintView.Core.Measures;
using ShintView.Core.Past;
using ShintView.Core.Services;
using ShintView.Core.Settings;
using ShintView.Windows.Assistant;
using ShintView.Windows.Desktop;
using ShintView.Windows.Disk;
using ShintView.Windows.Hardware;
using ShintView.Windows.Measures;
using ShintView.Windows.Programs;

namespace ShintView.App.Desktop;

[SupportedOSPlatform("windows10.0.17763")]
public sealed class DesktopHost : IDisposable
{
    private static readonly TimeSpan SaveDelay = TimeSpan.FromMilliseconds(400);

    private static readonly TimeSpan BeforeFirstLook = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan BetweenLooks = TimeSpan.FromHours(24);
    private static readonly TimeSpan BetweenChanges = TimeSpan.FromMinutes(30);

    public static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ShintView");

    private static readonly string? ScannerFingerprint = typeof(DesktopHost).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>().SingleOrDefault(data => data.Key == nameof(ScannerFingerprint))?.Value;

    public static readonly SettingsFile File = new(Path.Combine(Folder, "settings.json"));

    private readonly IClassicDesktopStyleApplicationLifetime _lifetime;
    private StartingWindow? _starting;
    private readonly JournalFile _journal = new(Path.Combine(Folder, "accepted-actions.json"));
    private readonly LocalAi _ai;

    private readonly DispatcherTimer _saving;
    private Task _lastSave = Task.CompletedTask;
    private readonly DispatcherTimer _looking;
    private readonly DispatcherTimer _comparing;
    private readonly SystemMeter _meter = new();
    private readonly SoundPlayer _sounds = new(LoadSound);
    private readonly Preferences _preferences;
    private readonly ShellViewModel _shell;
    private readonly PcWatcher _watcher;
    private readonly NotificationIcon _tray;
    private readonly WidgetHost _widget;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private FrontKeeper? _front;
    private MainWindow? _window;
    private bool _isExplainingAnError;
    private bool _isFollowingStartup;

    public DesktopHost(
        IClassicDesktopStyleApplicationLifetime lifetime, SingleInstance instance, LoadedSettings loaded, StartingWindow? starting)
    {
        _lifetime = lifetime;
        _starting = starting;
        Dispatcher.UIThread.UnhandledException += OnUnexpectedError;
        _preferences = new Preferences(loaded.Settings);
        _ai = new LocalAi(new AiPlaces(() => _shell?.Disk.Tree), SuggestedAi.Tested);
        var protectedScan = new ProtectedScan(Path.Combine(AppContext.BaseDirectory, "ShintView.Scanner.exe"), ScannerFingerprint);
        protectedScan.Answered += () => Dispatcher.UIThread.Post(StayInFront);
        var startup = new WindowsStartup(Path.Combine(Folder, "added-to-startup.json"));
        _shell = new ShellViewModel(_preferences, new AppServices(
            new ProgramCloser(_meter.Programs), new WindowsDisk(Path.Combine(Folder, "scans"), protectedScan), _sounds, new ProgramIcons(),
            Updates.FromGitHub(() => _lifetime.Shutdown()), new WindowsHardware(),
            new AnalysisServices(new AnalysisFile(Path.Combine(Folder, "components.json")), new WindowsPages()))
        {
            Assistant = new AssistantServices(_ai, startup, new ProgramCards(), new WindowsBin(), new Browser()),
            Past = new PastServices(
                new WindowsInventory(startup),
                new PastFile<ChangeMemory>(Path.Combine(Folder, "changes.json"), PastJson.Default.ChangeMemory),
                new PastFile<IReadOnlyList<Slowdown>>(Path.Combine(Folder, "slowdowns.json"), PastJson.Default.IReadOnlyListSlowdown)),
            Software = new Winget(),
        });
        _shell.Settings.WasRepaired = loaded.WasRepaired;
        foreach (var action in _journal.Load())
        {
            _shell.Journal.Add(action);
        }

        _shell.Journal.CollectionChanged += (_, _) => _journal.Save(_shell.Journal);

        _saving = new DispatcherTimer(SaveDelay, DispatcherPriority.Background, (_, _) => SaveInBackground()) { IsEnabled = false };
        _preferences.PropertyChanged += (_, change) => OnPreferenceChanged(change.PropertyName);
        Texts.Current.PropertyChanged += (_, _) => _saving.Start();
        ApplyAppearance();
        if (WindowsPreferences.StartsWithWindows != false)
        {
            WindowsPreferences.StartWithWindows(_preferences.StartsWithWindows);
        }

        FollowStartup();
        _shell.Programs.Startup!.PropertyChanged += (_, _) => FollowStartup();

        var widget = new WidgetViewModel(_preferences.Widget, _preferences.Thresholds);
        _tray = new NotificationIcon(BuildMenu);
        _tray.Opened += OpenWindow;
        _shell.Components.Told += new AnalysisNotice(
            _shell.Components,
            _preferences,
            () => _window is { IsActive: true, WindowState: not WindowState.Minimized },
            (title, text) => _tray.Notify(title, text, isWarning: false, OpenComponents)).Tell;
        _widget = new WidgetHost(_preferences, widget);
        _widget.Clicked += OpenWindow;
        _shell.Widget.PlaceWithMouse = _widget.LetTheUserPlaceIt;
        _tray.DesktopChanged += () => Dispatcher.UIThread.Post(_widget.Refresh);
        _watcher = new PcWatcher(_meter, _shell, widget);
        _watcher.Judged += (snapshot, verdict) =>
            _tray.SetTooltip($"ShintView\n{DiagnosisText.From(verdict.Main, snapshot).Title}");
        _watcher.Alerted += Alert;
        _watcher.Start();

        _looking = new DispatcherTimer(BeforeFirstLook, DispatcherPriority.Background, OnTimeToLook);
        _looking.Start();
        _comparing = new DispatcherTimer(BetweenChanges, DispatcherPriority.Background, (_, _) => _ = _shell.Past!.LookAsync());
        _comparing.Start();

        instance.WhenStartedAgain(() => Dispatcher.UIThread.Post(OpenWindow));
        if (!_preferences.HasFinishedWelcome || lifetime.Args?.Contains(WindowsPreferences.BackgroundArgument) != true)
        {
            OpenWindow();
        }
    }

    public void Dispose()
    {
        Dispatcher.UIThread.UnhandledException -= OnUnexpectedError;
        _looking.Stop();
        _comparing.Stop();
        _watcher.Dispose();
        _ai.Dispose();
        _widget.Close();
        _tray.Dispose();
        _meter.Dispose();
        _saving.Stop();
        _lastSave.Wait();
        File.Save(_preferences.ToSettings());
    }

    private static byte[] LoadSound(AlertSound sound)
    {
        using var file = AssetLoader.Open(new Uri($"avares://ShintView/Assets/Sounds/{sound}.wav"));
        using var copy = new MemoryStream();
        file.CopyTo(copy);
        return copy.ToArray();
    }

    private void Alert(Diagnosis diagnosis, SystemSnapshot snapshot)
    {
        _sounds.Play(_preferences.SoundOf(diagnosis.Level), _preferences.Volume);
        if (diagnosis.Level == AlertLevel.Critical)
        {
            var text = DiagnosisText.From(diagnosis, snapshot);
            _tray.Notify(text.Title, $"{text.Cause}\n{text.Advice}", isWarning: true, OpenWindow);
        }
    }

    private void OnPreferenceChanged(string? name)
    {
        _saving.Start();
        switch (name)
        {
            case nameof(Preferences.Appearance):
                ApplyAppearance();
                break;
            case nameof(Preferences.StartsWithWindows) when !_isFollowingStartup:
                WindowsPreferences.StartWithWindows(_preferences.StartsWithWindows);
                break;
        }
    }

    private void FollowStartup()
    {
        _isFollowingStartup = true;
        _preferences.StartsWithWindows = WindowsPreferences.StartsWithWindows == true;
        _isFollowingStartup = false;
    }

    private async void OnUnexpectedError(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        Trace.TraceError("Unexpected error: {0}", e.Exception);
        if (_isExplainingAnError)
        {
            return;
        }

        _isExplainingAnError = true;
        await _shell.AskAsync(new DialogViewModel(
            Texts.Current["error.title"], Texts.Current["error.text"], Texts.Current["dialog.understood"]));
        _isExplainingAnError = false;
    }

    private async void OnTimeToLook(object? sender, EventArgs e)
    {
        _looking.Interval = BetweenLooks;
        await Task.WhenAll(_shell.Update.LookAsync(), _shell.Past!.LookAsync());
    }

    private void SaveInBackground()
    {
        if (!_lastSave.IsCompleted)
        {
            return;
        }

        _saving.Stop();
        var settings = _preferences.ToSettings();
        _lastSave = Task.Run(() => File.Save(settings));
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
                _shell.Disk.Release();
                _watcher.IsWindowOpen = false;
            };
            _watcher.IsWindowOpen = true;
            _window.Show();
            if (_starting is { } starting)
            {
                _starting = null;
                Dispatcher.UIThread.Post(starting.Dispose, DispatcherPriority.Background);
            }
        }

        if (_window.WindowState == WindowState.Minimized)
        {
            _window.WindowState = WindowState.Normal;
        }

        _window.Activate();
    }

    private void StayInFront()
    {
        var keeper = new FrontKeeper();
        _front = keeper;
        DispatcherTimer.Run(
            () =>
            {
                if (_front != keeper || _window?.TryGetPlatformHandle()?.Handle is not { } window)
                {
                    return false;
                }

                var front = DesktopWindow.IsPassedByAnother(window) switch
                {
                    null => Front.Nobody,
                    false => DesktopWindow.IsInUse ? Front.ShintView : Front.ShintViewWithoutKeyboard,
                    true => Front.Another,
                };
                var (now, sinceLastInput) = (_clock.Elapsed, DesktopWindow.SinceLastInput);
                var pointed = front == Front.ShintViewWithoutKeyboard ? DesktopWindow.PointedInUse : null;
                if (keeper.MustReturn(front, _shell.Disk.IsLoading, now, sinceLastInput))
                {
                    OpenWindow();
                    DesktopWindow.ShowAboveOthers(window);
                }
                else if (keeper.MustYield(pointed, now, sinceLastInput))
                {
                    DesktopWindow.PutBehind(window, pointed!.Value.Window);
                }

                return !keeper.IsOver;
            },
            FrontKeeper.Pace);
    }

    private void OpenComponents()
    {
        _shell.OpenComponents();
        OpenWindow();
    }

    private void StayOnTopOrNot()
    {
        var staysOnTop = !_preferences.WidgetPlace.StaysOnTop;
        _preferences.WidgetPlace = _preferences.WidgetPlace with { StaysOnTop = staysOnTop, PassesClicks = staysOnTop };
    }

    private IReadOnlyList<TrayItem> BuildMenu() =>
    [
        new(Texts.Current["tray.open"], OpenWindow),
        .. _preferences.ShowsWidget ? HidingChoices() : [ShowingChoice()],
        new(Texts.Current["tray.move"], () => _shell.Widget.PlaceCommand.Execute(null)),
        new(Texts.Current["tray.ontop"], StayOnTopOrNot, _preferences.WidgetPlace.StaysOnTop),
        new(
            Texts.Current["tray.clicks"],
            () => _preferences.WidgetPlace = _preferences.WidgetPlace with { PassesClicks = !_preferences.WidgetPlace.PassesClicks },
            _preferences.WidgetPlace.PassesClicks),
        new(Texts.Current["tray.quit"], () => _lifetime.Shutdown(), StartsGroup: true),
    ];

    private TrayItem[] HidingChoices() =>
    [
        new(Texts.Current["tray.hide.hour"], () => _preferences.HideWidget(isForAnHour: true), StartsGroup: true),
        new(Texts.Current["tray.hide"], () => _preferences.HideWidget(isForAnHour: false)),
    ];

    private TrayItem ShowingChoice() => new(
        _preferences.WidgetHiddenUntil is { } end
            ? Texts.Current.Format("tray.show.until", ("time", Texts.Format.Hour(end.LocalDateTime)))
            : Texts.Current["tray.show"],
        () => _preferences.ShowsWidget = true,
        StartsGroup: true);
}
