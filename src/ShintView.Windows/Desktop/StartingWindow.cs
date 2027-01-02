using System.Runtime.InteropServices;
using Microsoft.Win32;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace ShintView.Windows.Desktop;

/// <summary>Drawn by Windows alone, on its own thread: it is there before the first screen, which needs far more to load.</summary>
public sealed class StartingWindow : IDisposable
{
    private const string ClassName = "ShintView.Starting";
    private const string Themes = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const int Width = 280;
    private const int Height = 160;
    private const int IconSide = 48;
    private const int TextSize = 16;

    private readonly string _text;
    private readonly int _dpi = (int)PInvoke.GetDpiForSystem();
    private readonly bool _isDark;
    private readonly WNDPROC _procedure;
    private readonly ManualResetEventSlim _isShown = new();
    private HWND _window;

    public StartingWindow(string text, bool? isDark)
    {
        _text = text;
        _isDark = isDark ?? Registry.GetValue(Themes, "AppsUseLightTheme", 1) is 0;
        _procedure = Receive;
        new Thread(Run) { IsBackground = true, Name = ClassName }.Start();
    }

    private SYS_COLOR_INDEX Ground => _isDark ? SYS_COLOR_INDEX.COLOR_WINDOWTEXT : SYS_COLOR_INDEX.COLOR_WINDOW;

    private SYS_COLOR_INDEX Ink => _isDark ? SYS_COLOR_INDEX.COLOR_WINDOW : SYS_COLOR_INDEX.COLOR_WINDOWTEXT;

    public void Dispose()
    {
        _isShown.Wait();
        PInvoke.PostMessage(_window, PInvoke.WM_CLOSE, default, default);
        _isShown.Dispose();
    }

    private int Scale(int length) => length * _dpi / 96;

    private unsafe void Run()
    {
        var module = PInvoke.GetModuleHandle((PCWSTR)null);
        fixed (char* name = ClassName, title = _text)
        {
            var kind = new WNDCLASSEXW
            {
                cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
                lpfnWndProc = _procedure,
                hInstance = module,
                lpszClassName = name,
                hbrBackground = PInvoke.GetSysColorBrush(Ground),
            };
            _ = PInvoke.RegisterClassEx(kind);
            var (width, height) = (Scale(Width), Scale(Height));
            _window = PInvoke.CreateWindowEx(
                WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_TOPMOST,
                name,
                title,
                WINDOW_STYLE.WS_POPUP | WINDOW_STYLE.WS_BORDER | WINDOW_STYLE.WS_VISIBLE,
                (PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_CXSCREEN) - width) / 2,
                (PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_CYSCREEN) - height) / 2,
                width,
                height,
                HWND.Null,
                HMENU.Null,
                module,
                null);
        }

        // The front belongs to the first window of a starting program: this one takes it so that the real window can have it next.
        PInvoke.SetForegroundWindow(_window);
        _isShown.Set();
        while (!_window.IsNull && PInvoke.GetMessage(out var message, HWND.Null, 0, 0).Value > 0)
        {
            PInvoke.DispatchMessage(message);
        }
    }

    private LRESULT Receive(HWND window, uint message, WPARAM first, LPARAM second)
    {
        switch (message)
        {
            case PInvoke.WM_PAINT:
                Paint(window);
                return new LRESULT(0);
            case PInvoke.WM_DESTROY:
                PInvoke.PostQuitMessage(0);
                return new LRESULT(0);
            default:
                return PInvoke.DefWindowProc(window, message, first, second);
        }
    }

    private unsafe void Paint(HWND window)
    {
        var side = Scale(IconSide);
        var icon = (HICON)PInvoke.LoadImage(
            PInvoke.GetModuleHandle((PCWSTR)null), (char*)PInvoke.IDI_APPLICATION, GDI_IMAGE_TYPE.IMAGE_ICON, side, side, default).Value;
        var canvas = PInvoke.BeginPaint(window, out var painting);
        PInvoke.DrawIconEx(canvas, (Scale(Width) - side) / 2, Scale(32), icon, side, side, 0, default, DI_FLAGS.DI_NORMAL);
        var look = new LOGFONTW { lfHeight = -Scale(TextSize), lfWeight = 400, lfFaceName = "Segoe UI" };
        fixed (char* text = _text)
        {
            var font = PInvoke.CreateFontIndirect(&look);
            var before = PInvoke.SelectObject(canvas, font);
            PInvoke.SetBkMode(canvas, BACKGROUND_MODE.TRANSPARENT);
            PInvoke.SetTextColor(canvas, (COLORREF)PInvoke.GetSysColor(Ink));
            var area = new RECT(0, Scale(96), Scale(Width), Scale(128));
            _ = PInvoke.DrawText(canvas, text, _text.Length, &area, DRAW_TEXT_FORMAT.DT_CENTER | DRAW_TEXT_FORMAT.DT_VCENTER | DRAW_TEXT_FORMAT.DT_SINGLELINE);
            PInvoke.SelectObject(canvas, before);
            PInvoke.DeleteObject(font);
        }

        PInvoke.EndPaint(window, painting);
        PInvoke.DestroyIcon(icon);
    }
}
