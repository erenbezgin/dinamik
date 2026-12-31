using System.Runtime.InteropServices;
using System.Text;
using Microsoft.UI.Dispatching;
using Windows.Storage.Streams;

namespace Dinamik;

/// <summary>One thing that was copied, kept in the exact form Windows handed it over so it can be put back.</summary>
sealed record ClipItem(uint Format, byte[] Data, string Text)
{
    public bool IsImage => Format == ClipboardHistory.Bitmap;
    public bool IsFiles => Format == ClipboardHistory.Files;
}

/// <summary>
/// Remembers what was copied while Dinamik runs. It lives in memory only and is never written to disk. Copies that
/// password managers mark as private are skipped.
/// </summary>
sealed class ClipboardHistory
{
    public const uint Bitmap = 8, UnicodeText = 13, Files = 15; // CF_DIB, CF_UNICODETEXT, CF_HDROP
    const int MaxItems = 30, MaxBytes = 64 << 20;

    static readonly uint ExcludeFromMonitors = RegisterClipboardFormatW("ExcludeClipboardContentFromMonitorProcessing"),
        ViewerIgnore = RegisterClipboardFormatW("Clipboard Viewer Ignore"), CanInclude = RegisterClipboardFormatW("CanIncludeInClipboardHistory");

    readonly nint _hwnd;
    readonly DispatcherQueue _ui;
    readonly List<ClipItem> _items = [];
    uint _own;
    bool _listening;

    public IReadOnlyList<ClipItem> Items => _items;
    public event Action? Changed;

    public ClipboardHistory(IslandWindow window)
    {
        (_hwnd, _ui) = (window.Handle, window.DispatcherQueue);
        window.Message += (_, msg, _, _) => { if (msg == WM_CLIPBOARDUPDATE) OnCopied(); };
    }

    public void Enable(bool on)
    {
        if (on == _listening) return;
        _listening = on;
        if (on) AddClipboardFormatListener(_hwnd);
        else { RemoveClipboardFormatListener(_hwnd); Clear(); }
    }

    public void Clear() { _items.Clear(); Changed?.Invoke(); }
    public void Remove(ClipItem item) { _items.Remove(item); Changed?.Invoke(); }

    async void OnCopied()
    {
        uint sequence = GetClipboardSequenceNumber();
        if (sequence == _own) return;
        // Off the UI thread: asking for the data can wait on the program that copied it.
        var item = await Task.Run(async () =>
        {
            for (int attempt = 0; attempt < 5; attempt++)
            {
                if (attempt > 0) await Task.Delay(60); // another program has the clipboard open
                if (GetClipboardSequenceNumber() != sequence) return null; // a newer copy is on its way
                if (!OpenClipboard(0)) continue;
                try { return Read(); }
                finally { CloseClipboard(); }
            }
            return null;
        });
        if (item is not null && _listening) Add(item);
    }

    void Add(ClipItem item)
    {
        _items.RemoveAll(i => i.Format == item.Format && i.Data.AsSpan().SequenceEqual(item.Data));
        _items.Insert(0, item);
        while (_items.Count > MaxItems || (_items.Count > 1 && _items.Sum(i => (long)i.Data.Length) > MaxBytes)) _items.RemoveAt(_items.Count - 1);
        Changed?.Invoke();
    }

    static ClipItem? Read()
    {
        if (IsClipboardFormatAvailable(ExcludeFromMonitors) || IsClipboardFormatAvailable(ViewerIgnore)) return null;
        if (Bytes(CanInclude) is { Length: >= 4 } allowed && BitConverter.ToInt32(allowed) == 0) return null;
        if (Bytes(Files) is { } files)
        {
            var names = FileNames(files);
            return names.Count == 0 ? null : new(Files, files, string.Join(", ", names.Select(Path.GetFileName)));
        }
        if (Bytes(UnicodeText) is { } raw)
        {
            string text = MemoryMarshal.Cast<byte, char>(raw).ToString();
            int end = text.IndexOf('\0');
            if (end >= 0) text = text[..end];
            return string.IsNullOrWhiteSpace(text) ? null : new(UnicodeText, Encoding.Unicode.GetBytes(text + "\0"), text);
        }
        return Bytes(Bitmap) is { Length: > 40 } image ? new(Bitmap, image, $"{BitConverter.ToInt32(image, 4)} × {Math.Abs(BitConverter.ToInt32(image, 8))}") : null;
    }

    static byte[]? Bytes(uint format)
    {
        if (!IsClipboardFormatAvailable(format)) return null;
        nint handle = GetClipboardData(format);
        if (handle == 0) return null;
        nuint size = GlobalSize(handle);
        nint data = size is 0 or > MaxBytes ? 0 : GlobalLock(handle);
        if (data == 0) return null;
        var bytes = new byte[size];
        Marshal.Copy(data, bytes, 0, bytes.Length);
        GlobalUnlock(handle);
        return bytes;
    }

    /// <summary>A DROPFILES header, then null-terminated paths up to an empty one.</summary>
    static List<string> FileNames(byte[] data)
    {
        int start = BitConverter.ToInt32(data, 0);
        bool wide = BitConverter.ToInt32(data, 16) != 0;
        if (start < 20 || start >= data.Length) return [];
        string all = (wide ? Encoding.Unicode : Encoding.Default).GetString(data, start, data.Length - start);
        int end = all.IndexOf("\0\0", StringComparison.Ordinal);
        return [.. (end >= 0 ? all[..end] : all).Split('\0', StringSplitOptions.RemoveEmptyEntries)];
    }

    /// <summary>Puts an item back on the clipboard, ready to paste.</summary>
    public bool Copy(ClipItem item)
    {
        if (!OpenClipboard(_hwnd)) return false;
        bool done = false;
        try
        {
            const uint Movable = 2;
            nint memory = GlobalAlloc(Movable, (nuint)item.Data.Length);
            nint data = memory == 0 ? 0 : GlobalLock(memory);
            if (data != 0)
            {
                Marshal.Copy(item.Data, 0, data, item.Data.Length);
                GlobalUnlock(memory);
                EmptyClipboard();
                done = SetClipboardData(item.Format, memory) != 0;
            }
            if (!done && memory != 0) GlobalFree(memory); // on success Windows owns it
        }
        finally { CloseClipboard(); }
        if (!done) return false;
        _own = GetClipboardSequenceNumber();
        _items.Remove(item);
        _items.Insert(0, item);
        Changed?.Invoke();
        return true;
    }

    /// <summary>The clipboard holds a bitmap without its file header; add one so it can be decoded.</summary>
    public static async Task<IRandomAccessStream> AsBmpAsync(ClipItem item)
    {
        var d = item.Data;
        int header = BitConverter.ToInt32(d, 0), bits = BitConverter.ToInt16(d, 14), compression = BitConverter.ToInt32(d, 16), colors = BitConverter.ToInt32(d, 32);
        const int BitFields = 3;
        int extra = compression == BitFields && header == 40 ? 12 : 0;
        if (colors == 0 && bits <= 8) colors = 1 << bits;
        var file = new byte[14];
        (file[0], file[1]) = ((byte)'B', (byte)'M');
        BitConverter.TryWriteBytes(file.AsSpan(2), 14 + d.Length);
        BitConverter.TryWriteBytes(file.AsSpan(10), 14 + header + extra + colors * 4);
        var stream = new InMemoryRandomAccessStream();
        using var writer = new DataWriter(stream);
        writer.WriteBytes(file);
        writer.WriteBytes(d);
        await writer.StoreAsync();
        writer.DetachStream();
        stream.Seek(0);
        return stream;
    }

    const uint WM_CLIPBOARDUPDATE = 0x31D;
    [DllImport("user32")] static extern bool AddClipboardFormatListener(nint hwnd);
    [DllImport("user32")] static extern bool RemoveClipboardFormatListener(nint hwnd);
    [DllImport("user32")] static extern bool OpenClipboard(nint owner);
    [DllImport("user32")] static extern bool CloseClipboard();
    [DllImport("user32")] static extern bool EmptyClipboard();
    [DllImport("user32")] static extern bool IsClipboardFormatAvailable(uint format);
    [DllImport("user32")] static extern uint GetClipboardSequenceNumber();
    [DllImport("user32")] static extern nint GetClipboardData(uint format);
    [DllImport("user32")] static extern nint SetClipboardData(uint format, nint memory);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern uint RegisterClipboardFormatW(string name);
    [DllImport("kernel32")] static extern nint GlobalAlloc(uint flags, nuint size);
    [DllImport("kernel32")] static extern nint GlobalFree(nint memory);
    [DllImport("kernel32")] static extern nint GlobalLock(nint memory);
    [DllImport("kernel32")] static extern bool GlobalUnlock(nint memory);
    [DllImport("kernel32")] static extern nuint GlobalSize(nint memory);
}
