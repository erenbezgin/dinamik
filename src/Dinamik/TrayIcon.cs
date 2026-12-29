using System.Runtime.InteropServices;

namespace Dinamik;

sealed class TrayIcon : IDisposable
{
    const uint Add = 0, Modify = 1, Delete = 2;
    readonly uint _taskbarCreated = Native.RegisterWindowMessageW("TaskbarCreated");
    readonly IslandWindow _window;
    readonly Action _settings, _exit;
    Native.NOTIFYICONDATA _data;

    public TrayIcon(IslandWindow window, Action settings, Action exit)
    {
        (_window, _settings, _exit) = (window, settings, exit);
        const uint IconType = 1, LoadFromFile = 0x10;
        _data = new()
        {
            Size = Marshal.SizeOf<Native.NOTIFYICONDATA>(), Hwnd = window.Handle, Id = 1, Flags = 7, CallbackMessage = Native.WM_APP, Tip = "Dinamik", Info = "", InfoTitle = "",
            Icon = Native.LoadImageW(0, Path.Combine(AppContext.BaseDirectory, "Assets", "Dinamik.ico"), IconType, 32, 32, LoadFromFile),
        };
        Native.Shell_NotifyIconW(Add, ref _data);
        window.Message += OnMessage;
    }

    void OnMessage(nint hwnd, uint msg, nint wp, nint lp)
    {
        if (msg == _taskbarCreated) Native.Shell_NotifyIconW(Add, ref _data); // Explorer restarted
        else if (msg == Native.WM_APP && (uint)lp == Native.WM_LBUTTONUP) _settings();
        else if (msg == Native.WM_APP && (uint)lp == Native.WM_RBUTTONUP) ShowMenu();
    }

    void ShowMenu()
    {
        const uint ReturnCommand = 0x100, RightButton = 2, Separator = 0x800;
        var menu = Native.CreatePopupMenu();
        Native.AppendMenuW(menu, 0, 1, Text.Settings_);
        Native.AppendMenuW(menu, Separator, 0, null);
        Native.AppendMenuW(menu, 0, 2, Text.Exit);
        Native.GetCursorPos(out var p);
        Native.SetForegroundWindow(_window.Handle); // without this the menu would not close on an outside click
        int choice = Native.TrackPopupMenu(menu, ReturnCommand | RightButton, p.X, p.Y, 0, _window.Handle, 0);
        Native.DestroyMenu(menu);
        if (choice == 1) _settings();
        if (choice == 2) _exit();
    }

    public void Dispose() => Native.Shell_NotifyIconW(Delete, ref _data);
}
