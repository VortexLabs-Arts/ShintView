using System.ComponentModel;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;

namespace ShintView.Windows.Desktop;

public sealed record TrayItem(string Text, Action Run, bool IsChecked = false, bool StartsGroup = false);

public sealed class NotificationIcon : IDisposable
{
    private const string ClassName = "ShintView.Tray";
    private const uint IconId = 1;
    private const uint IconMessage = PInvoke.WM_USER + 1;
    private const uint MenuFlags = 0x0100 | 0x0002;

    // The delegate is kept here: Windows calls it for as long as the window lives.
    private readonly WNDPROC _procedure;
    private readonly uint _taskbarCreated;
    private readonly Func<IReadOnlyList<TrayItem>> _menu;
    private readonly HICON _icon;
    private HWND _window;
    private string _tooltip = "ShintView";
    private Action? _whenPressed;

    public unsafe NotificationIcon(Func<IReadOnlyList<TrayItem>> menu)
    {
        _menu = menu;
        _procedure = Receive;
        _taskbarCreated = PInvoke.RegisterWindowMessage("TaskbarCreated");
        var module = PInvoke.GetModuleHandle((PCWSTR)null);
        var size = PInvoke.GetSystemMetricsForDpi(SYSTEM_METRICS_INDEX.SM_CXSMICON, PInvoke.GetDpiForSystem());
        _icon = (HICON)PInvoke.LoadImage(
            module, (char*)PInvoke.IDI_APPLICATION, GDI_IMAGE_TYPE.IMAGE_ICON, size, size, default).Value;
        fixed (char* name = ClassName)
        {
            var kind = new WNDCLASSEXW
            {
                cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
                lpfnWndProc = _procedure,
                hInstance = module,
                lpszClassName = name,
            };
            _ = PInvoke.RegisterClassEx(kind);

            // Not a message-only window: those never receive "TaskbarCreated" nor display changes.
            _window = PInvoke.CreateWindowEx(
                WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_NOACTIVATE,
                name, name, WINDOW_STYLE.WS_POPUP, 0, 0, 0, 0, HWND.Null, HMENU.Null, module, null);
        }

        if (_window.IsNull)
        {
            throw new Win32Exception();
        }

        Add();
    }

    public event Action? Opened;

    public event Action? DesktopChanged;

    public void SetTooltip(string text)
    {
        if (text == _tooltip)
        {
            return;
        }

        _tooltip = text;
        var data = Data(NOTIFY_ICON_DATA_FLAGS.NIF_TIP | NOTIFY_ICON_DATA_FLAGS.NIF_SHOWTIP);
        data.szTip = Shorten(_tooltip, 127);
        PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_MODIFY, data);
    }

    public void Notify(string title, string text, bool isWarning, Action whenPressed)
    {
        _whenPressed = whenPressed;
        var data = Data(NOTIFY_ICON_DATA_FLAGS.NIF_INFO);
        data.szInfoTitle = Shorten(title, 63);
        data.szInfo = Shorten(text, 255);
        data.dwInfoFlags = (isWarning ? NOTIFY_ICON_INFOTIP_FLAGS.NIIF_WARNING : NOTIFY_ICON_INFOTIP_FLAGS.NIIF_INFO)
            | NOTIFY_ICON_INFOTIP_FLAGS.NIIF_NOSOUND
            | NOTIFY_ICON_INFOTIP_FLAGS.NIIF_RESPECT_QUIET_TIME;
        PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_MODIFY, data);
    }

    public void Dispose()
    {
        if (!_window.IsNull)
        {
            PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_DELETE, Data(default));
            PInvoke.DestroyWindow(_window);
            _window = HWND.Null;
            PInvoke.DestroyIcon(_icon);
        }
    }

    private static string Shorten(string text, int length) => text.Length <= length ? text : text[..(length - 1)] + "…";

    private NOTIFYICONDATAW Data(NOTIFY_ICON_DATA_FLAGS flags) => new()
    {
        cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATAW>(),
        hWnd = _window,
        uID = IconId,
        uFlags = flags,
    };

    private void Add()
    {
        var data = Data(NOTIFY_ICON_DATA_FLAGS.NIF_MESSAGE
            | NOTIFY_ICON_DATA_FLAGS.NIF_ICON
            | NOTIFY_ICON_DATA_FLAGS.NIF_TIP
            | NOTIFY_ICON_DATA_FLAGS.NIF_SHOWTIP);
        data.uCallbackMessage = IconMessage;
        data.hIcon = _icon;
        data.szTip = Shorten(_tooltip, 127);
        PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_ADD, data);
        data.Anonymous.uVersion = PInvoke.NOTIFYICON_VERSION_4;
        PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_SETVERSION, data);
    }

    private LRESULT Receive(HWND window, uint message, WPARAM first, LPARAM second)
    {
        if (message == IconMessage)
        {
            switch ((uint)(second.Value & 0xFFFF))
            {
                case PInvoke.NIN_BALLOONUSERCLICK:
                    _whenPressed?.Invoke();
                    break;
                case PInvoke.NIN_SELECT:
                case PInvoke.NIN_SELECT | 1:
                    Opened?.Invoke();
                    break;
                case PInvoke.WM_CONTEXTMENU:
                    ShowMenu((short)(first.Value & 0xFFFF), (short)((first.Value >> 16) & 0xFFFF));
                    break;
            }

            return new LRESULT(0);
        }

        if (message == _taskbarCreated)
        {
            Add();
            DesktopChanged?.Invoke();
        }
        else if (message == PInvoke.WM_DISPLAYCHANGE
            || message == PInvoke.WM_SETTINGCHANGE
            || (message == PInvoke.WM_POWERBROADCAST
                && first.Value is PInvoke.PBT_APMRESUMEAUTOMATIC or PInvoke.PBT_APMRESUMESUSPEND))
        {
            DesktopChanged?.Invoke();
        }

        return PInvoke.DefWindowProc(window, message, first, second);
    }

    private unsafe void ShowMenu(int x, int y)
    {
        var items = _menu();
        var menu = PInvoke.CreatePopupMenu();
        try
        {
            for (var index = 0; index < items.Count; index++)
            {
                if (items[index].StartsGroup)
                {
                    PInvoke.AppendMenu(menu, MENU_ITEM_FLAGS.MF_SEPARATOR, 0, null);
                }

                fixed (char* text = items[index].Text)
                {
                    PInvoke.AppendMenu(
                        menu,
                        items[index].IsChecked ? MENU_ITEM_FLAGS.MF_CHECKED : MENU_ITEM_FLAGS.MF_STRING,
                        (nuint)index + 1,
                        text);
                }
            }

            // Without a foreground window, the menu would stay open after a click elsewhere.
            PInvoke.SetForegroundWindow(_window);
            var chosen = PInvoke.TrackPopupMenuEx(menu, MenuFlags, x, y, _window, null).Value;
            PInvoke.PostMessage(_window, PInvoke.WM_NULL, default, default);
            if (chosen > 0)
            {
                items[chosen - 1].Run();
            }
        }
        finally
        {
            PInvoke.DestroyMenu(menu);
        }
    }
}
