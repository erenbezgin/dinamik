using System.Runtime.InteropServices;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;

namespace Dinamik;

/// <summary>Lets files be dragged out of the island into any program, just as from Explorer.</summary>
static class DragSource
{
    const int Copy = 1, Link = 4; // not Move: letting go over a folder must never take the original away
    const double Threshold = 5;

    /// <summary>True from the first movement until the button is let go.</summary>
    public static bool Active { get; private set; }

    public static void Attach(FrameworkElement handle, nint window, Func<IReadOnlyList<string>> paths)
    {
        Windows.Foundation.Point? start = null;
        handle.PointerPressed += (_, e) => start = e.GetCurrentPoint(handle) is { Properties.IsLeftButtonPressed: true, PointerDeviceType: PointerDeviceType.Mouse } p ? p.Position : null;
        handle.PointerReleased += (_, _) => start = null;
        handle.PointerExited += (_, _) => { if (start is not null) Begin(); }; // a quick flick skips the threshold
        handle.PointerMoved += (_, e) =>
        {
            if (start is not { } s) return;
            var p = e.GetCurrentPoint(handle);
            if (!p.Properties.IsLeftButtonPressed) start = null;
            else if (Math.Abs(p.Position.X - s.X) + Math.Abs(p.Position.Y - s.Y) > Threshold) Begin();
        };

        void Begin()
        {
            start = null;
            if (Active) return;
            Active = true;
            handle.ReleasePointerCaptures();
            // Dragging runs its own message loop, which must not start inside a pointer event.
            handle.DispatcherQueue.TryEnqueue(() =>
            {
                try { Run(window, paths()); }
                catch (Exception e) { Log.Write(e); }
                finally { Active = false; }
            });
        }
    }

    static void Run(nint window, IReadOnlyList<string> paths)
    {
        var ids = new List<nint>();
        try
        {
            foreach (string path in paths)
                if (SHParseDisplayName(path, 0, out nint id, 0, out _) == 0) ids.Add(id);
            if (ids.Count == 0) return;
            Marshal.ThrowExceptionForHR(SHCreateShellItemArrayFromIDLists((uint)ids.Count, [.. ids], out var items));
            items.BindToHandler(0, new("B8C0BD9F-ED24-455C-83E6-D5390C4FE8C4"), new("0000010E-0000-0000-C000-000000000046"), out nint data);
            using var over = new CancellationTokenSource();
            uint thread = GetCurrentThreadId();
            _ = Task.Run(() => FeedMouse(thread, over.Token));
            try { SHDoDragDrop(window, data, 0, Copy | Link, out _); }
            finally { over.Cancel(); Marshal.Release(data); }
        }
        finally { foreach (nint id in ids) Marshal.FreeCoTaskMem(id); }
    }

    /// <summary>
    /// WinUI takes the mouse for itself, so the loop that Windows runs during a drag hears nothing of it and would
    /// never end. Tell it where the mouse is and when the button is let go.
    /// </summary>
    static void FeedMouse(uint thread, CancellationToken over)
    {
        const int LeftButton = 1;
        const uint Move = 0x200, Up = 0x202;
        while (!over.WaitHandle.WaitOne(10))
        {
            nint listener = Native.CaptureOf(thread);
            if (listener == 0) continue;
            Native.GetCursorPos(out var p);
            Native.ScreenToClient(listener, ref p);
            bool down = (Native.GetAsyncKeyState(LeftButton) & 0x8000) != 0;
            Native.PostMessage(listener, down ? Move : Up, down ? 1 : 0, (p.Y << 16) | (p.X & 0xFFFF));
        }
    }

    [DllImport("kernel32")] static extern uint GetCurrentThreadId();
    [ComImport, Guid("B63EA76D-1F85-456F-A19C-48159EFA858B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemArray { void BindToHandler(nint context, in Guid handler, in Guid type, out nint result); }

    [DllImport("shell32", CharSet = CharSet.Unicode)] static extern int SHParseDisplayName(string name, nint context, out nint id, uint ask, out uint got);
    [DllImport("shell32")] static extern int SHCreateShellItemArrayFromIDLists(uint count, nint[] ids, out IShellItemArray items);
    [DllImport("shell32")] static extern int SHDoDragDrop(nint window, nint data, nint source, int allowed, out int effect);
}
