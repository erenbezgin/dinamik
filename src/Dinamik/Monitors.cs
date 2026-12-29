using System.Runtime.InteropServices;
using System.Text;

namespace Dinamik;

static class Monitors
{
    static readonly HashSet<string> Shell = ["Progman", "WorkerW", "Shell_TrayWnd", "XamlExplorerHostIslandWindow", "Windows.UI.Core.CoreWindow", "MultitaskingViewFrame", "ForegroundStaging"];

    public static List<(nint Handle, string Device, bool Primary)> All()
    {
        var list = new List<(nint, string, bool)>();
        Native.EnumDisplayMonitors(0, 0, (m, _, _, _) => { var i = Info(m); list.Add((m, i.Device, (i.Flags & 1) != 0)); return true; }, 0);
        return list;
    }

    /// <summary>The chosen screen, or the primary one if it is unplugged.</summary>
    public static nint Find(string device)
    {
        var all = All();
        var chosen = all.FirstOrDefault(m => m.Device == device);
        return chosen.Handle != 0 ? chosen.Handle : all.FirstOrDefault(m => m.Primary).Handle;
    }

    public static Native.MONITORINFOEX Info(nint monitor)
    {
        var info = new Native.MONITORINFOEX { Size = Marshal.SizeOf<Native.MONITORINFOEX>(), Device = "" };
        Native.GetMonitorInfoW(monitor, ref info);
        return info;
    }

    public static bool IsFullscreen(nint hwnd, nint monitor)
    {
        if (hwnd == 0 || Native.MonitorFromWindow(hwnd, 2) != monitor) return false;
        Native.GetWindowRect(hwnd, out var w);
        var m = Info(monitor).Monitor;
        if (w.Left > m.Left || w.Top > m.Top || w.Right < m.Right || w.Bottom < m.Bottom) return false;
        // A maximised window with an auto-hiding taskbar also covers the screen, but keeps its caption.
        long style = Native.GetWindowLong(hwnd, Native.GWL_STYLE);
        if (Native.IsZoomed(hwnd) && (style & Native.WS_CAPTION) == Native.WS_CAPTION) return false;
        var name = new StringBuilder(64);
        Native.GetClassNameW(hwnd, name, 64);
        return !Shell.Contains(name.ToString());
    }
}
