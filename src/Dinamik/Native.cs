using System.Runtime.InteropServices;
using System.Text;

namespace Dinamik;

/// <summary>Win32 calls that WinUI has no equivalent for.</summary>
static class Native
{
    public const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
    public const long WS_CAPTION = 0x00C00000, WS_THICKFRAME = 0x00040000, WS_POPUP = 0x80000000;
    public const long WS_EX_TOPMOST = 0x8, WS_EX_TOOLWINDOW = 0x80, WS_EX_APPWINDOW = 0x40000, WS_EX_NOACTIVATE = 0x08000000,
        WS_EX_LAYERED = 0x80000, WS_EX_TRANSPARENT = 0x20;
    public const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOACTIVATE = 0x10, SWP_FRAMECHANGED = 0x20;
    public const int SW_HIDE = 0, SW_SHOWNOACTIVATE = 4;
    public static readonly nint HWND_TOPMOST = -1;

    public const uint WM_ERASEBKGND = 0x14, WM_SETTINGCHANGE = 0x1A, WM_MOUSEACTIVATE = 0x21, WM_DISPLAYCHANGE = 0x7E,
        WM_COMMAND = 0x111, WM_LBUTTONUP = 0x202, WM_RBUTTONUP = 0x205, WM_DPICHANGED = 0x2E0, WM_APP = 0x8000;
    public const int MA_NOACTIVATE = 3;

    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] public struct MARGINS { public int L, R, T, B; }
    [StructLayout(LayoutKind.Sequential)] public struct BLURBEHIND { public int Flags; public bool Enable; public nint Region; public bool Transition; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct MONITORINFOEX
    {
        public int Size; public RECT Monitor, Work; public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct NOTIFYICONDATA
    {
        public int Size; public nint Hwnd; public uint Id, Flags, CallbackMessage; public nint Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
        public uint State, StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
        public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string InfoTitle;
        public uint InfoFlags; public Guid Guid; public nint BalloonIcon;
    }

    public delegate nint SubclassProc(nint hwnd, uint msg, nint wp, nint lp, nuint id, nuint data);
    public delegate bool MonitorEnumProc(nint monitor, nint hdc, nint rect, nint data);

    [DllImport("comctl32")] public static extern bool SetWindowSubclass(nint hwnd, SubclassProc proc, nuint id, nuint data);
    [DllImport("comctl32")] public static extern nint DefSubclassProc(nint hwnd, uint msg, nint wp, nint lp);

    [DllImport("user32", EntryPoint = "GetWindowLongPtrW")] public static extern nint GetWindowLong(nint hwnd, int index);
    [DllImport("user32", EntryPoint = "SetWindowLongPtrW")] public static extern nint SetWindowLong(nint hwnd, int index, nint value);
    [DllImport("user32")] public static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int w, int h, uint flags);
    [DllImport("user32")] public static extern bool ShowWindow(nint hwnd, int cmd);
    [DllImport("user32")] public static extern int SetWindowRgn(nint hwnd, nint region, bool redraw);
    [DllImport("user32")] public static extern bool GetWindowRect(nint hwnd, out RECT rect);
    [DllImport("user32")] public static extern bool GetClientRect(nint hwnd, out RECT rect);
    [DllImport("user32")] public static extern bool GetCursorPos(out POINT point);
    [DllImport("user32")] public static extern nint GetWindow(nint hwnd, uint relation);
    [DllImport("user32")] public static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32")] public static extern short GetAsyncKeyState(int key);
    [StructLayout(LayoutKind.Sequential)]
    public struct BITMAPINFOHEADER
    {
        public int Size, Width, Height; public short Planes, BitCount;
        public int Compression, ImageSize, XPels, YPels, ColorsUsed, ColorsImportant, FirstColor;
    }

    [DllImport("user32", SetLastError = true)] public static extern bool UpdateLayeredWindow(nint hwnd, nint screen, nint position, in POINT size, nint source, in POINT origin, uint key, in int blend, uint flags);
    [DllImport("gdi32")] public static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32")] public static extern bool DeleteDC(nint dc);
    [DllImport("gdi32")] public static extern nint CreateDIBSection(nint dc, in BITMAPINFOHEADER info, uint usage, out nint bits, nint section, uint offset);
    [DllImport("gdi32")] public static extern nint SelectObject(nint dc, nint obj);
    [StructLayout(LayoutKind.Sequential)] struct GUITHREADINFO { public int Size, Flags; public nint Active, Focus, Capture, MenuOwner, MoveSize, Caret; public RECT CaretRect; }
    [DllImport("user32")] static extern bool GetGUIThreadInfo(uint thread, ref GUITHREADINFO info);

    /// <summary>True while the user drags or resizes a window.</summary>
    public static bool IsMovingWindow()
    {
        var info = new GUITHREADINFO { Size = Marshal.SizeOf<GUITHREADINFO>() };
        return GetGUIThreadInfo(0, ref info) && (info.Flags & 2) != 0;
    }

    [DllImport("user32")] static extern void mouse_event(uint flags, int x, int y, int data, nint extra);
    /// <summary>
    /// While some programs are active, Windows agrees to keep another window on top and then does not. It does so
    /// after being told the opposite first.
    /// </summary>
    public static void KeepOnTop(nint hwnd)
    {
        const nint NotTopmost = -2;
        const uint OnlyOrder = SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE;
        SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, OnlyOrder);
        if ((GetWindowLong(hwnd, GWL_EXSTYLE) & WS_EX_TOPMOST) != 0) return;
        SetWindowPos(hwnd, NotTopmost, 0, 0, 0, 0, OnlyOrder);
        SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, OnlyOrder);
    }

    /// <summary>The window of that thread which has captured the mouse, if any.</summary>
    public static nint CaptureOf(uint thread)
    {
        var info = new GUITHREADINFO { Size = Marshal.SizeOf<GUITHREADINFO>() };
        return GetGUIThreadInfo(thread, ref info) ? info.Capture : 0;
    }

    [DllImport("user32")] public static extern bool ScreenToClient(nint hwnd, ref POINT p);
    [DllImport("user32", EntryPoint = "PostMessageW")] public static extern bool PostMessage(nint hwnd, uint msg, nint wp, nint lp);

    static int _nudge = 1;
    /// <summary>Moves the mouse one pixel to and fro, so that a drag held still notices the window that opened under it.</summary>
    public static void NudgeMouse() => mouse_event(1, _nudge = -_nudge, 0, 0, 0);

    [DllImport("user32")] public static extern nint GetForegroundWindow();
    [DllImport("user32")] public static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32")] public static extern bool IsZoomed(nint hwnd);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern int GetClassNameW(nint hwnd, StringBuilder name, int max);
    [DllImport("user32")] public static extern int FillRect(nint hdc, in RECT rect, nint brush);
    [DllImport("user32")] public static extern nint MonitorFromWindow(nint hwnd, uint flags);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfoW(nint monitor, ref MONITORINFOEX info);
    [DllImport("user32")] public static extern bool EnumDisplayMonitors(nint hdc, nint clip, MonitorEnumProc proc, nint data);
    [DllImport("shcore")] public static extern int GetDpiForMonitor(nint monitor, int type, out uint x, out uint y);

    [DllImport("gdi32")] public static extern nint CreateRectRgn(int l, int t, int r, int b);
    [DllImport("gdi32")] public static extern nint CreateRoundRectRgn(int l, int t, int r, int b, int w, int h);
    [DllImport("gdi32")] public static extern nint GetStockObject(int index);
    [DllImport("gdi32")] public static extern bool DeleteObject(nint obj);

    [DllImport("dwmapi")] public static extern int DwmSetWindowAttribute(nint hwnd, int attr, in int value, int size);
    [DllImport("dwmapi")] public static extern int DwmGetWindowAttribute(nint hwnd, int attr, out int value, int size);
    [DllImport("dwmapi")] public static extern int DwmExtendFrameIntoClientArea(nint hwnd, in MARGINS margins);
    [DllImport("dwmapi")] public static extern int DwmEnableBlurBehindWindow(nint hwnd, in BLURBEHIND blur);

    [DllImport("shell32", CharSet = CharSet.Unicode)] public static extern bool Shell_NotifyIconW(uint message, ref NOTIFYICONDATA data);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessageW(string name);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern nint LoadImageW(nint instance, string name, uint type, int w, int h, uint flags);
    [DllImport("user32")] public static extern nint CreatePopupMenu();
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern bool AppendMenuW(nint menu, uint flags, nuint id, string? text);
    [DllImport("user32")] public static extern int TrackPopupMenu(nint menu, uint flags, int x, int y, int reserved, nint hwnd, nint rect);
    [DllImport("user32")] public static extern bool DestroyMenu(nint menu);
}
