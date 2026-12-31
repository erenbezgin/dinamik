using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.UI.Dispatching;

namespace Dinamik;

sealed class Download(string path)
{
    public string Path { get; set; } = path;
    public string Name { get; set; } = "";
    public long Size { get; set; }
    /// <summary>Bytes a second, smoothed. Zero while it stands still.</summary>
    public double Speed { get; set; }
    public DateTime Grew { get; set; }
    public bool Seen { get; set; }
}

/// <summary>
/// Browser downloads. Windows offers no list of them, but browsers write to a file with its own extension until they
/// are done, so this watches the Downloads folder. Browsers do not reveal the total size while downloading; the
/// amount and speed are shown instead of a percentage.
/// </summary>
sealed partial class DownloadService
{
    static readonly string[] Partial = [".crdownload", ".part", ".opdownload"]; // Chromium, Firefox, Opera
    static readonly TimeSpan Stalled = TimeSpan.FromSeconds(4);

    readonly DispatcherQueue _ui;
    readonly DispatcherQueueTimer _timer;
    readonly List<Download> _all = [];
    FileSystemWatcher? _watcher;
    DateTime _measured;

    /// <summary>Those that have grown since Dinamik first saw them; leftovers of old downloads never do.</summary>
    public IReadOnlyList<Download> Items { get; private set; } = [];
    public bool Active => Items.Any(d => d.Speed > 0);
    public event Action? Changed;
    /// <summary>Raised with the path of the finished file.</summary>
    public event Action<string>? Finished;

    public DownloadService(DispatcherQueue ui)
    {
        _ui = ui;
        _timer = ui.CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(1);
        _timer.Tick += (_, _) => Measure();
    }

    public void Enable(bool on)
    {
        if (on == _watcher is not null) return;
        if (!on)
        {
            _watcher!.Dispose();
            _watcher = null;
            _all.Clear();
            Publish();
            return;
        }
        try
        {
            string folder = Folder();
            _watcher = new FileSystemWatcher(folder) { NotifyFilter = NotifyFilters.FileName };
            _watcher.Created += (_, e) => _ui.TryEnqueue(() => Track(e.FullPath));
            _watcher.Deleted += (_, e) => _ui.TryEnqueue(() => Drop(e.FullPath));
            _watcher.Renamed += (_, e) => _ui.TryEnqueue(() => Rename(e.OldFullPath, e.FullPath));
            _watcher.EnableRaisingEvents = true;
            foreach (string file in Directory.EnumerateFiles(folder)) Track(file);
        }
        catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException) { Log.Write(e); }
    }

    static bool IsPartial(string path) => Partial.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
    Download? Find(string path) => _all.Find(d => d.Path.Equals(path, StringComparison.OrdinalIgnoreCase));

    void Track(string path)
    {
        if (_watcher is null || !IsPartial(path) || Find(path) is not null) return;
        _all.Add(new Download(path) { Name = NameOf(path), Size = SizeOf(path) });
        if (_timer.IsRunning) return;
        _measured = DateTime.UtcNow;
        _timer.Start();
    }

    /// <summary>Gone without becoming a finished file: cancelled.</summary>
    void Drop(string path)
    {
        if (Find(path) is not { } d) return;
        _all.Remove(d);
        Publish();
    }

    void Rename(string from, string to)
    {
        if (Find(from) is not { } d) { Track(to); return; }
        if (IsPartial(to)) { (d.Path, d.Name) = (to, NameOf(to)); return; } // the browser settled on a name
        Drop(from);
        Finished?.Invoke(to);
    }

    void Measure()
    {
        var now = DateTime.UtcNow;
        double seconds = Math.Max(0.1, (now - _measured).TotalSeconds);
        _measured = now;
        foreach (var d in _all.ToList())
        {
            long size = SizeOf(d.Path);
            if (size < 0) { _all.Remove(d); continue; } // missed event
            if (size > d.Size)
            {
                double speed = (size - d.Size) / seconds;
                d.Speed = d.Speed > 0 ? d.Speed * 0.7 + speed * 0.3 : speed;
                (d.Size, d.Grew, d.Seen) = (size, now, true);
            }
            else if (now - d.Grew > Stalled) d.Speed = 0;
        }
        Publish();
    }

    void Publish()
    {
        if (_all.Count == 0) _timer.Stop();
        bool before = Items.Count > 0;
        Items = [.. _all.Where(d => d.Seen)];
        if (before || Items.Count > 0) Changed?.Invoke();
    }

    static long SizeOf(string path)
    {
        try { return new FileInfo(path).Length; }
        catch (IOException) { return -1; }
        catch (UnauthorizedAccessException) { return -1; }
    }

    /// <summary>The file's future name, or empty while the browser still uses a made-up one such as "Unconfirmed 1234".</summary>
    static string NameOf(string path)
    {
        string name = Path.GetFileNameWithoutExtension(path);
        return Path.HasExtension(name) || !MadeUp().IsMatch(name) ? name : "";
    }

    [GeneratedRegex(@"^\S+ \d+$")] private static partial Regex MadeUp();

    static string Folder()
    {
        var downloads = new Guid("374DE290-123F-4565-9164-39C4925E467B");
        if (SHGetKnownFolderPath(downloads, 0, 0, out nint text) != 0) return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        try { return Marshal.PtrToStringUni(text)!; }
        finally { Marshal.FreeCoTaskMem(text); }
    }

    [DllImport("shell32")] static extern int SHGetKnownFolderPath(in Guid id, uint flags, nint token, out nint path);
}
