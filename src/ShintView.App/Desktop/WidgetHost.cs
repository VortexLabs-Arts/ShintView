using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using ShintView.App.Theme;
using ShintView.App.ViewModels;
using ShintView.App.Views;
using ShintView.Core.Services;
using ShintView.Core.Widgets;
using ShintView.Windows.Desktop;

namespace ShintView.App.Desktop;

[SupportedOSPlatform("windows10.0.17763")]
public sealed class WidgetHost
{
    private static readonly TimeSpan Pace = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan MenuFade = TimeSpan.FromMilliseconds(300);

    private readonly Preferences _preferences;
    private readonly WidgetViewModel _widget;
    private readonly DispatcherTimer _watch;
    private WidgetWindow? _window;
    private IReadOnlyList<Window> _frozen = [];
    private bool _isBeingPlaced;

    public WidgetHost(Preferences preferences, WidgetViewModel widget)
    {
        _preferences = preferences;
        _widget = widget;
        _watch = new DispatcherTimer(Pace, DispatcherPriority.Background, (_, _) => Watch());
        preferences.PropertyChanged += (_, change) => OnPreferenceChanged(change.PropertyName);
        Refresh();
    }

    public event Action? Clicked;

    public void Refresh()
    {
        if (!_preferences.ShowsWidget || _isBeingPlaced)
        {
            CloseWidget();
        }
        else if (_window is null)
        {
            Open();
        }

        _watch.IsEnabled = _window is not null || _preferences.WidgetHiddenUntil is not null;
        Watch();
        Place();
    }

    public async void LetTheUserPlaceIt()
    {
        if (_isBeingPlaced)
        {
            return;
        }

        _isBeingPlaced = true;
        Refresh();
        try
        {
            await Task.Delay(MenuFade);
            Freeze();
        }
        catch
        {
            EndPlacing(null);
            throw;
        }
    }

    public void Close()
    {
        EndPlacing(null);
        _watch.Stop();
        CloseWidget();
    }

    private void CloseWidget()
    {
        _window?.Close();
        _window = null;
    }

    private void Freeze()
    {
        var first = FrozenWindow();
        _frozen = [first];
        Screen[] screens = [.. first.Screens.All.OrderByDescending(screen => screen.IsPrimary)];
        DeskScreen[] areas = [.. screens.Select(screen => new DeskScreen(AreaOf(screen.Bounds), AreaOf(screen.WorkingArea), screen.Scaling))];
        var pictures = areas.Select(area => PictureOf(area.All)).ToArray();
        var placing = new PlacingViewModel(_widget, _preferences.WidgetPlace, areas, EndPlacing);
        _frozen = [first, .. areas.Skip(1).Select(_ => FrozenWindow())];
        foreach (var (window, area, picture) in _frozen.Zip(areas, pictures))
        {
            window.Content = new PlacingView { Screen = area, Frozen = picture, DataContext = placing };
            window.Position = new PixelPoint(area.All.X, area.All.Y);
            window.Closed += (_, _) => picture?.Dispose();
            window.Show();
            window.WindowState = WindowState.FullScreen;
        }

        first.Screens.Changed += (_, _) => EndPlacing(null);
        first.Activate();
        ((PlacingView)first.Content!).TakeFocus();
    }

    private Window FrozenWindow()
    {
        var window = new Window
        {
            CanResize = false,
            ShowInTaskbar = false,
            Title = Texts.Current["tray.move"],
            Topmost = true,
            WindowDecorations = WindowDecorations.None,
        };
        window.Deactivated += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            if (_frozen.Contains(window) && !_frozen.Any(other => other.IsActive))
            {
                EndPlacing(null);
            }
        });
        return window;
    }

    private static Bitmap? PictureOf(ScreenArea area) => ScreenPicture.Take(area.X, area.Y, area.Width, area.Height) is { } pixels
        ? ProgramPictures.ToBitmap(new IconPixels(area.Width, area.Height, pixels), AlphaFormat.Opaque)
        : null;

    private void EndPlacing(WidgetPlace? place)
    {
        if (!_isBeingPlaced)
        {
            return;
        }

        _isBeingPlaced = false;
        var frozen = _frozen;
        _frozen = [];
        foreach (var window in frozen)
        {
            window.Close();
        }

        if (place is not null)
        {
            _preferences.WidgetPlace = _preferences.WidgetPlace with
            {
                Corner = place.Corner, X = place.X, Y = place.Y, AlignsToCorners = place.AlignsToCorners,
            };
        }

        Refresh();
    }

    private void Open()
    {
        _window = new WidgetWindow { DataContext = _widget };
        _window.Clicked += () => Clicked?.Invoke();
        _window.Dragged += Keep;
        _window.SizeChanged += (_, _) => Place();
        _window.Show();
    }

    private void OnPreferenceChanged(string? name)
    {
        switch (name)
        {
            case nameof(Preferences.Widget):
                _widget.Style = _preferences.Widget;
                break;
            case nameof(Preferences.Thresholds):
                _widget.Thresholds = _preferences.Thresholds;
                break;
            case nameof(Preferences.WidgetPlace) or nameof(Preferences.ShowsWidget):
                Refresh();
                break;
        }
    }

    private void Keep(PixelPoint position)
    {
        _preferences.WidgetPlace = _preferences.WidgetPlace with { Corner = WidgetCorner.Free, X = position.X, Y = position.Y };
        Refresh();
    }

    private void Watch()
    {
        _preferences.ShowWidgetOnceItIsTime();
        if (_window?.TryGetPlatformHandle()?.Handle is not { } handle)
        {
            return;
        }

        var place = _preferences.WidgetPlace;
        DesktopWindow.NeverTakeFocus(handle, place.PassesClicks);
        var isVisible = place.StaysOnTop || !DesktopWindow.IsScreenTaken(handle);
        if (isVisible != _window.IsVisible)
        {
            _window.IsVisible = isVisible;
        }

        if (isVisible && place.StaysOnTop)
        {
            DesktopWindow.PutAboveEverything(handle);
        }
    }

    private void Place()
    {
        if (_window is not { IsDragging: false } window || window.Screens.Primary is not { } main)
        {
            return;
        }

        var size = PixelSize.FromSize(window.Bounds.Size, window.DesktopScaling);
        var (x, y) = WidgetPlacement.Locate(
            _preferences.WidgetPlace,
            size.Width,
            size.Height,
            (int)(WidgetPlacement.Margin * main.Scaling),
            AreaOf(main.WorkingArea),
            [.. window.Screens.All.Select(screen => AreaOf(screen.WorkingArea))]);
        window.Position = new PixelPoint(x, y);
    }

    private static ScreenArea AreaOf(PixelRect area) => new(area.X, area.Y, area.Width, area.Height);
}
