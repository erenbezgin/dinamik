using Microsoft.UI.Dispatching;
using Windows.Graphics.Imaging;
using Windows.Media.Control;
using Windows.Storage.Streams;
using Windows.UI;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Manager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;

namespace Dinamik;

/// <summary>Follows whatever Windows considers the current media session. All events arrive on the UI thread.</summary>
sealed class MediaService(DispatcherQueue ui)
{
    Manager? _manager;
    Session? _session;
    int _version;
    string _trackKey = "";

    public bool HasMedia { get; private set; }
    public bool Playing { get; private set; }
    public string Title { get; private set; } = "";
    public string Artist { get; private set; } = "";
    /// <summary>The program that plays.</summary>
    public string App { get; private set; } = "";
    public IRandomAccessStream? Cover { get; private set; }
    public Color Accent { get; private set; } = DefaultAccent;
    public bool CanNext { get; private set; }
    public bool CanPrevious { get; private set; }
    public bool CanSeek { get; private set; }
    public TimeSpan Duration { get; private set; }
    /// <summary>When playback last stopped, so stale paused media can step aside.</summary>
    public DateTime PausedAt { get; private set; }

    TimeSpan _position;
    DateTimeOffset _positionAt;
    double _rate = 1;

    public static readonly Color DefaultAccent = Color.FromArgb(255, 255, 255, 255);

    public event Action? TrackChanged;
    public event Action? PlaybackChanged;

    public TimeSpan Position
    {
        get
        {
            var p = Playing ? _position + (DateTimeOffset.UtcNow - _positionAt) * _rate : _position;
            return p < TimeSpan.Zero ? TimeSpan.Zero : p > Duration ? Duration : p;
        }
    }

    public async Task StartAsync()
    {
        _manager = await Manager.RequestAsync();
        _manager.CurrentSessionChanged += (_, _) => ui.TryEnqueue(Attach);
        Attach();
    }

    void Attach()
    {
        if (_session is not null)
        {
            _session.MediaPropertiesChanged -= OnMedia;
            _session.PlaybackInfoChanged -= OnPlayback;
            _session.TimelinePropertiesChanged -= OnTimeline;
        }
        _session = _manager!.GetCurrentSession();
        if (_session is not null)
        {
            _session.MediaPropertiesChanged += OnMedia;
            _session.PlaybackInfoChanged += OnPlayback;
            _session.TimelinePropertiesChanged += OnTimeline;
        }
        ReadPlayback();
        ReadTimeline();
        _ = ReadTrackAsync();
    }

    void OnMedia(Session s, object _) => ui.TryEnqueue(() => _ = ReadTrackAsync());
    void OnPlayback(Session s, object _) => ui.TryEnqueue(ReadPlayback);
    void OnTimeline(Session s, object _) => ui.TryEnqueue(() => { ReadTimeline(); PlaybackChanged?.Invoke(); });

    void ReadPlayback()
    {
        bool was = Playing;
        try
        {
            var info = _session?.GetPlaybackInfo();
            Playing = info?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            _rate = info?.PlaybackRate ?? 1;
            CanNext = info?.Controls.IsNextEnabled ?? false;
            CanPrevious = info?.Controls.IsPreviousEnabled ?? false;
            CanSeek = info?.Controls.IsPlaybackPositionEnabled ?? false;
        }
        catch (Exception e) { Log.Write(e); Playing = false; }
        if (was != Playing)
        {
            if (!Playing) PausedAt = DateTime.UtcNow;
            ReadTimeline();
        }
        PlaybackChanged?.Invoke();
    }

    void ReadTimeline()
    {
        try
        {
            var t = _session?.GetTimelineProperties();
            if (t is null) { Duration = _position = TimeSpan.Zero; return; }
            Duration = t.EndTime - t.StartTime;
            _position = t.Position - t.StartTime;
            // Some players never fill this in and report the year 1601.
            _positionAt = t.LastUpdatedTime.Year < 2000 ? DateTimeOffset.UtcNow : t.LastUpdatedTime;
        }
        catch (Exception e) { Log.Write(e); }
    }

    async Task ReadTrackAsync(int attempt = 0)
    {
        int version = ++_version;
        string title = "", artist = "";
        IRandomAccessStream? cover = null;
        var accent = DefaultAccent;
        try
        {
            if (_session is { } session && await session.TryGetMediaPropertiesAsync() is { } p)
            {
                title = p.Title ?? "";
                artist = string.IsNullOrEmpty(p.Artist) ? p.AlbumTitle ?? "" : p.Artist;
                if (p.Thumbnail is { } thumb)
                {
                    try
                    {
                        cover = await CopyAsync(thumb);
                        accent = await AccentAsync(cover);
                    }
                    catch (Exception e) { Log.Write(e); cover = null; }
                }
            }
        }
        catch (Exception e)
        {
            // A player that has only just started often answers "device not ready".
            if (attempt == 4) Log.Write(e);
            else
            {
                await Task.Delay(250 << attempt);
                if (version == _version) await ReadTrackAsync(attempt + 1);
                return;
            }
        }
        if (version != _version) return; // a newer track arrived while reading

        // Players often announce a track first and its cover a moment later; keep quiet about exact repeats.
        string key = $"{_session is null}|{title}|{artist}|{cover?.Size}";
        if (key == _trackKey) return;
        _trackKey = key;
        HasMedia = _session is not null && (title.Length > 0 || artist.Length > 0);
        (Title, Artist, Cover, Accent) = (title, artist, cover, accent);
        App = _session?.SourceAppUserModelId ?? "";
        ReadTimeline();
        TrackChanged?.Invoke();
    }

    static async Task<IRandomAccessStream> CopyAsync(IRandomAccessStreamReference source)
    {
        using var input = await source.OpenReadAsync();
        var copy = new InMemoryRandomAccessStream();
        await RandomAccessStream.CopyAsync(input, copy);
        return copy;
    }

    /// <summary>Picks the most colourful area of the cover and lifts it enough to read on black.</summary>
    static async Task<Color> AccentAsync(IRandomAccessStream image)
    {
        image.Seek(0);
        var decoder = await BitmapDecoder.CreateAsync(image);
        var data = await decoder.GetPixelDataAsync(BitmapPixelFormat.Rgba8, BitmapAlphaMode.Ignore,
            new BitmapTransform { ScaledWidth = 8, ScaledHeight = 8, InterpolationMode = BitmapInterpolationMode.Fant },
            ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
        var px = data.DetachPixelData();
        double best = -1; int r = 255, g = 255, b = 255;
        for (int i = 0; i + 3 < px.Length; i += 4)
        {
            int max = Math.Max(px[i], Math.Max(px[i + 1], px[i + 2])), min = Math.Min(px[i], Math.Min(px[i + 1], px[i + 2]));
            double score = (max - min) * (0.4 + max / 255.0);
            if (score > best) { best = score; (r, g, b) = (px[i], px[i + 1], px[i + 2]); }
        }
        int top = Math.Max(1, Math.Max(r, Math.Max(g, b)));
        if (best < 20) return DefaultAccent;
        double lift = Math.Max(1, 225.0 / top);
        byte Mix(int c) => (byte)Math.Min(255, c * lift * 0.88 + 30);
        return Color.FromArgb(255, Mix(r), Mix(g), Mix(b));
    }

    public Task ToggleAsync() => Send(s => s.TryTogglePlayPauseAsync());
    public Task NextAsync() => Send(s => s.TrySkipNextAsync());
    public Task PreviousAsync() => Send(s => s.TrySkipPreviousAsync());
    public Task SeekAsync(TimeSpan to) => Send(s => s.TryChangePlaybackPositionAsync(to.Ticks));

    async Task Send(Func<Session, Windows.Foundation.IAsyncOperation<bool>> command)
    {
        if (_session is null) return;
        try { await command(_session); } catch (Exception e) { Log.Write(e); }
    }
}
