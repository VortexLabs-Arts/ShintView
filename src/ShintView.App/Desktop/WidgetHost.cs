using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Input;
using Avalonia.Threading;
using ShintView.App.ViewModels;
using ShintView.App.Views;
using ShintView.Core.Widgets;
using ShintView.Windows.Desktop;

namespace ShintView.App.Desktop;

[SupportedOSPlatform("windows10.0.17763")]
public sealed class WidgetHost
{
    private const double Margin = 16;
    private static readonly TimeSpan Pace = TimeSpan.FromSeconds(1);

    private readonly Preferences _preferences;
    private readonly WidgetViewModel _widget;
    private readonly DispatcherTimer _watch;
    private WidgetWindow? _window;
    private bool _isBeingMoved;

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
        if (_preferences.ShowsWidget && _window is null)
        {
            Open();
        }
        else if (!_preferences.ShowsWidget)
        {
            Close();
        }

        Watch();
        Place();
    }

    public void LetTheUserMoveIt()
    {
        _isBeingMoved = true;
        _preferences.ShowsWidget = true;
        Refresh();
    }

    public void Close()
    {
        _isBeingMoved = false;
        _watch.Stop();
        _window?.Close();
        _window = null;
    }

    private void Open()
    {
        _window = new WidgetWindow { DataContext = _widget };
        _window.Clicked += () => Clicked?.Invoke();
        _window.Dragged += Keep;
        _window.SizeChanged += (_, _) => Place();
        _window.Show();
        _watch.Start();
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
        _isBeingMoved = false;
        _preferences.WidgetPlace = _preferences.WidgetPlace with { Corner = WidgetCorner.Free, X = position.X, Y = position.Y };
        Refresh();
    }

    private void Watch()
    {
        if (_window?.TryGetPlatformHandle()?.Handle is not { } handle)
        {
            return;
        }

        var place = _preferences.WidgetPlace;
        DesktopWindow.NeverTakeFocus(handle, place.PassesClicks && !_isBeingMoved);
        _window.Cursor = _isBeingMoved ? new Cursor(StandardCursorType.SizeAll) : null;
        var isVisible = place.StaysOnTop || _isBeingMoved || !DesktopWindow.IsScreenTaken(handle);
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
            (int)(Margin * main.Scaling),
            AreaOf(main.WorkingArea),
            [.. window.Screens.All.Select(screen => AreaOf(screen.WorkingArea))]);
        window.Position = new PixelPoint(x, y);
    }

    private static ScreenArea AreaOf(PixelRect area) => new(area.X, area.Y, area.Width, area.Height);
}
