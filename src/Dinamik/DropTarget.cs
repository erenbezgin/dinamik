using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace Dinamik;

/// <summary>
/// Takes files dropped on a window. WinUI registers no drop target for a borderless layered window like the island,
/// so this talks to Windows itself.
/// </summary>
[ComVisible(true), ClassInterface(ClassInterfaceType.None)]
public sealed class DropTarget : DropTarget.IDropTarget
{
    const int None = 0, Copy = 1;
    const short FileDrop = 15;
    static readonly short Descriptor = (short)RegisterClipboardFormatW("FileGroupDescriptorW"), Contents = (short)RegisterClipboardFormatW("FileContents");

    readonly nint _window;
    readonly IDropTargetHelper? _picture; // draws what is being dragged under the cursor
    bool _files;

    /// <summary>Whether files are welcome right now.</summary>
    public Func<bool> Accepts { get; set; } = () => true;
    /// <summary>Files are being held over this place on the screen.</summary>
    public event Action<int, int>? Over;
    /// <summary>Paths of existing files, then names and contents of files that exist only inside the drag.</summary>
    public event Action<IReadOnlyList<string>, IReadOnlyList<(string Name, Action<Stream> Save)>>? Dropped;

    public DropTarget(nint window)
    {
        _window = window;
        OleInitialize(0);
        try { _picture = (IDropTargetHelper?)Activator.CreateInstance(Type.GetTypeFromCLSID(new("4657278A-411B-11D2-839A-00C04FD918D0"))!); }
        catch (Exception e) { Log.Write(e); }
        int error = RegisterDragDrop(window, this);
        EnumChildWindows(window, (child, _) => { RegisterDragDrop(child, this); return true; }, 0); // Windows asks only the innermost one
        if (error != 0) Log.Write(new COMException("RegisterDragDrop", error));
    }

    int IDropTarget.DragEnter(IDataObject data, int keys, POINT point, ref int effect)
    {
        _files = Accepts() && (Has(data, FileDrop) || Has(data, Descriptor));
        effect = Offer(point);
        _picture?.DragEnter(_window, data, ref point, effect);
        return 0;
    }

    int IDropTarget.DragOver(int keys, POINT point, ref int effect)
    {
        effect = Offer(point);
        _picture?.DragOver(ref point, effect);
        return 0;
    }

    int IDropTarget.DragLeave()
    {
        _picture?.DragLeave();
        return 0;
    }

    int IDropTarget.Drop(IDataObject data, int keys, POINT point, ref int effect)
    {
        effect = _files ? Copy : None;
        _picture?.Drop(data, ref point, effect);
        try { if (_files) Dropped?.Invoke(Paths(data), Loose(data)); }
        catch (Exception e) { Log.Write(e); effect = None; }
        return 0;
    }

    int Offer(POINT point)
    {
        if (!_files) return None;
        Over?.Invoke(point.X, point.Y);
        return Copy; // never Move, which would let the source delete the file
    }

    static FORMATETC Format(short id, int index = -1, TYMED kind = TYMED.TYMED_HGLOBAL) => new() { cfFormat = id, dwAspect = DVASPECT.DVASPECT_CONTENT, lindex = index, tymed = kind };

    static bool Has(IDataObject data, short id)
    {
        var format = Format(id);
        return data.QueryGetData(ref format) == 0;
    }

    static List<string> Paths(IDataObject data)
    {
        var paths = new List<string>();
        if (!Has(data, FileDrop)) return paths;
        var format = Format(FileDrop);
        data.GetData(ref format, out var medium);
        try
        {
            uint count = DragQueryFileW(medium.unionmember, uint.MaxValue, null, 0);
            for (uint i = 0; i < count; i++)
            {
                var path = new StringBuilder((int)DragQueryFileW(medium.unionmember, i, null, 0) + 1);
                DragQueryFileW(medium.unionmember, i, path, (uint)path.Capacity);
                paths.Add(path.ToString());
            }
        }
        finally { ReleaseStgMedium(ref medium); }
        return paths;
    }

    /// <summary>Pictures from a browser or attachments from a mail program: a list of names, each with its contents.</summary>
    static List<(string, Action<Stream>)> Loose(IDataObject data)
    {
        const int Entry = 592, NameOffset = 72, NameLength = 260, Attributes = 36, Folder = 0x10;
        var files = new List<(string, Action<Stream>)>();
        if (Has(data, FileDrop) || !Has(data, Descriptor)) return files;
        var format = Format(Descriptor);
        data.GetData(ref format, out var medium);
        try
        {
            nint list = GlobalLock(medium.unionmember);
            int count = Math.Min(Marshal.ReadInt32(list), (int)(GlobalSize(medium.unionmember) - 4) / Entry);
            for (int i = 0; i < count; i++)
            {
                nint entry = list + 4 + i * Entry;
                if ((Marshal.ReadInt32(entry + Attributes) & Folder) != 0) continue;
                string name = Marshal.PtrToStringUni(entry + NameOffset, NameLength);
                int index = i;
                files.Add((name[..Math.Max(0, name.IndexOf('\0'))], to => Save(data, index, to)));
            }
        }
        finally { GlobalUnlock(medium.unionmember); ReleaseStgMedium(ref medium); }
        return files;
    }

    static void Save(IDataObject data, int index, Stream to)
    {
        var format = Format(Contents, index, TYMED.TYMED_ISTREAM | TYMED.TYMED_HGLOBAL);
        data.GetData(ref format, out var medium);
        try
        {
            var buffer = new byte[65536];
            if (medium.tymed == TYMED.TYMED_ISTREAM)
            {
                var from = (IStream)Marshal.GetObjectForIUnknown(medium.unionmember);
                nint read = Marshal.AllocHGlobal(4);
                try
                {
                    while (true)
                    {
                        from.Read(buffer, buffer.Length, read);
                        int n = Marshal.ReadInt32(read);
                        if (n == 0) break;
                        to.Write(buffer, 0, n);
                    }
                }
                finally { Marshal.FreeHGlobal(read); }
            }
            else
            {
                nint from = GlobalLock(medium.unionmember);
                long size = (long)GlobalSize(medium.unionmember);
                for (long at = 0; at < size; at += buffer.Length)
                {
                    int n = (int)Math.Min(buffer.Length, size - at);
                    Marshal.Copy((nint)(from + at), buffer, 0, n);
                    to.Write(buffer, 0, n);
                }
                GlobalUnlock(medium.unionmember);
            }
        }
        finally { ReleaseStgMedium(ref medium); }
    }

    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }

    [ComImport, Guid("00000122-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComVisible(true)]
    public interface IDropTarget
    {
        [PreserveSig] int DragEnter(IDataObject data, int keys, POINT point, ref int effect);
        [PreserveSig] int DragOver(int keys, POINT point, ref int effect);
        [PreserveSig] int DragLeave();
        [PreserveSig] int Drop(IDataObject data, int keys, POINT point, ref int effect);
    }

    [ComImport, Guid("4657278B-411B-11D2-839A-00C04FD918D0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDropTargetHelper
    {
        [PreserveSig] int DragEnter(nint window, IDataObject data, ref POINT point, int effect);
        [PreserveSig] int DragLeave();
        [PreserveSig] int DragOver(ref POINT point, int effect);
        [PreserveSig] int Drop(IDataObject data, ref POINT point, int effect);
        [PreserveSig] int Show(bool show);
    }

    delegate bool EachChild(nint child, nint data);
    [DllImport("user32")] static extern bool EnumChildWindows(nint window, EachChild each, nint data);
    [DllImport("ole32")] static extern int OleInitialize(nint reserved);
    [DllImport("ole32")] static extern int RegisterDragDrop(nint window, IDropTarget target);
    [DllImport("ole32")] static extern void ReleaseStgMedium(ref STGMEDIUM medium);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern uint RegisterClipboardFormatW(string name);
    [DllImport("shell32", CharSet = CharSet.Unicode)] static extern uint DragQueryFileW(nint drop, uint index, StringBuilder? path, uint length);
    [DllImport("kernel32")] static extern nint GlobalLock(nint memory);
    [DllImport("kernel32")] static extern bool GlobalUnlock(nint memory);
    [DllImport("kernel32")] static extern nuint GlobalSize(nint memory);
}
