using System.Numerics;

using Microsoft.UI.Composition;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using Dinamik.Pages;

namespace Dinamik;

/// <summary>
/// The island. The window itself never moves or resizes while animating: it is a fixed transparent canvas,
/// and springs on the compositor thread change the shape drawn inside it. A window region keeps clicks
/// outside the shape going to whatever is underneath.
/// </summary>
public sealed partial class IslandWindow : Window
{
    enum View { Clock, Media, TimerSmall, DownloadSmall, Level, ClockOpen, MediaOpen, Page, Notification }

    const double CanvasW = 560, CanvasH = 280;
    const int OpenTicks = 5, CloseTicks = 2, DragTicks = 3; // of 80 ms each
    const int OfferTime = 700;
    static readonly TimeSpan NotificationTime = TimeSpan.FromSeconds(5), AlarmTime = TimeSpan.FromSeconds(20), ReminderTime = TimeSpan.FromSeconds(12), SensorTime = TimeSpan.FromSeconds(3), PausedMediaTime = TimeSpan.FromMinutes(2);

    readonly nint _hwnd;
    readonly Native.SubclassProc _proc;
    readonly DispatcherQueueTimer _tick, _levelTimer, _hoverTimer, _settle, _barTimer;
    readonly MediaService _media;
    readonly NotificationService _notifications;
    readonly ClipboardHistory _clipboard;
    readonly Countdown _countdown;
    readonly CalendarService _calendar;
    readonly DownloadService _downloads;
    readonly SensorService _sensors;
    readonly LevelService _levels;
    readonly PowerService _power;
    readonly (View View, FrameworkElement Layer)[] _layers;
    readonly Tray _tray = new();
    readonly Favorites _favorites = new();
    readonly Updater _updater = new(typeof(App).Assembly.GetName().Version!);
    internal Updater Updater => _updater;
    readonly ExtensionService _extensions;
    internal ExtensionService Extensions => _extensions;
    readonly List<(IIslandPage Page, Button Tab)> _pages = [];
    readonly TrayPage _trayPage;
    DropTarget _drop = null!;
    readonly TimerPage _timerPage = new();
    readonly DownloadsPage _downloadsPage = new();
    readonly ShortcutsPage _shortcutsPage;
    readonly Queue<IslandNotification> _queue = new();
    readonly bool _animate = new Windows.UI.ViewManagement.UISettings().AnimationsEnabled;

    Compositor _compositor = null!;
    CompositionRoundedRectangleGeometry _shape = null!;
    readonly List<Rectangle> _bars = [];

    View? _view;
    (double W, double H, double R)? _size;
    IIslandPage? _open, _last; // the chosen page, null being home, and the one last drawn
    bool _ready, _hover, _hidden;
    int _changing, _dragTicks;
    bool _pressedOutside;
    long _offered;
    bool _dotShown, _notch = Settings.Current.Notch;
    bool _resting, _clickedThrough;
    double _scale = 1;
    nint _monitor, _lastForeground;
    IslandNotification? _note;
    DateTime _noteUntil;

    public event Action? SettingsRequested;
    public event Action<nint, uint, nint, nint>? Message;
    public nint Handle => _hwnd;
    internal CalendarService Calendar => _calendar;

    public IslandWindow()
    {
        InitializeComponent();
        Title = "Dinamik";
        _hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        _media = new MediaService(DispatcherQueue);
        _notifications = new NotificationService(DispatcherQueue);
        _clipboard = new ClipboardHistory(this);
        _tray.Load();
        _favorites.Load();
        _favorites.Changed += () => { UpdateLike(); Refresh(); };
        var clipboardPage = new ClipboardPage();
        clipboardPage.Attach(_clipboard);
        _countdown = new Countdown(DispatcherQueue);
        _timerPage.Attach(_countdown);
        _calendar = new CalendarService(DispatcherQueue);
        var calendarPage = new CalendarPage();
        calendarPage.Attach(_calendar);
        calendarPage.ConnectRequested += () => SettingsRequested?.Invoke();
        _downloads = new DownloadService(DispatcherQueue);
        _downloadsPage.Attach(_downloads);
        _shortcutsPage = new ShortcutsPage(_hwnd);
        _shortcutsPage.Resized += Refresh;
        _trayPage = new TrayPage(_tray, _clipboard, _hwnd);
        _sensors = new SensorService(DispatcherQueue);
        _layers = [(View.Clock, ClockCompact), (View.Media, MediaCompact), (View.TimerSmall, TimerCompact), (View.DownloadSmall, DownloadCompact), (View.Level, LevelCompact), (View.ClockOpen, ClockExpanded), (View.MediaOpen, MediaExpanded), (View.Notification, NotificationView)];
        _power = new PowerService(DispatcherQueue);
        _power.PluggedChanged += () => ShowPower(_power.Plugged ? Text.PluggedIn : Text.Unplugged, _power.Plugged ? "\uE83E" : "\uE83F");
        _power.Low += () => ShowPower(Text.BatteryLow, "\uE850");
        _power.GadgetConnected += g => { if (!_hidden) Post(new(Text.Connected, g.Name, g.Battery is { } b ? $"{Text.Battery}: {(b / 100.0).ToString("P0", Text.Culture)}" : "", null, null) { Glyph = "\uE702", Time = SensorTime }); };
        var weatherPage = new WeatherPage(new WeatherService());
        weatherPage.ChooseRequested += () => SettingsRequested?.Invoke();
        _updater.Discovered += r => { if (!_hidden) Post(new(Text.Updates, Text.UpdateFound(r.Version), Text.UpdateTap, null, null) { Glyph = "\uE896", Tapped = () => SettingsRequested?.Invoke() }); };
        _extensions = new ExtensionService(DispatcherQueue);
        _extensions.Changed += () => { if (_ready) Refresh(); };
        _extensions.Notified += (x, text) => { if (!_hidden) Post(new(x.Name, text, "", null, null) { Glyph = x.Glyph, Time = SensorTime }); };
        foreach (var page in new IIslandPage[] { new FavoritesPage(_favorites), _shortcutsPage, _trayPage, clipboardPage, _timerPage, calendarPage, weatherPage, new SystemPage(_power), _downloadsPage, new ExtensionsPage(_extensions) }) AddPage(page);
        _proc = WndProc;
        ConfigureWindow();
        BuildBars();
        ApplyText();
        ApplyTheme();

        _tick = MakeTimer(1000, OnTick);
        _hoverTimer = MakeTimer(80, OnHoverTick);
        _levelTimer = MakeTimer(1600, () => { _levelTimer!.Stop(); Refresh(); });
        _barTimer = MakeTimer(50, StepBars);
        _settle = MakeTimer(650, () => { _settle!.Stop(); SetRegion(Shape(_view!.Value)); });
        Root.RightTapped += (_, _) => Message?.Invoke(_hwnd, Native.WM_APP, 0, (nint)Native.WM_RBUTTONUP);
        Root.Loaded += OnLoaded;
        _media.TrackChanged += OnTrackChanged;
        _media.PlaybackChanged += OnPlaybackChanged;
        _notifications.Arrived += n => { WindowsBanners.HideFor(n.AppId); if (!_hidden && _queue.Count < 5) { _queue.Enqueue(n); NextNotification(); } };
        _countdown.Changed += () =>
        {
            TimerSmall.Text = Countdown.Format(_countdown.Left);
            TimerSmall.Opacity = _countdown.Paused ? 0.5 : 1;
            Refresh();
        };
        _countdown.Finished += () =>
        {
            Countdown.PlayAlarm();
            Post(new(Text.Timer, Text.TimeUp, Text.Minutes((int)_countdown.Total.TotalMinutes), null, null) { Glyph = "\uE916", Time = AlarmTime, Tapped = Countdown.StopAlarm });
        };
        _calendar.Changed += UpdateNextEvent;
        _calendar.Due += e =>
        {
            int minutes = Math.Max(1, (int)Math.Ceiling((e.Start - DateTime.Now).TotalMinutes));
            string when = $"{Text.InMinutes(minutes)} · {e.Start.ToString("t", System.Globalization.CultureInfo.CurrentCulture)}";
            Post(new(Text.Calendar, e.Title.Length > 0 ? e.Title : Text.Untitled, e.Place.Length > 0 ? $"{when} · {e.Place}" : when, null, null) { Glyph = "\uE787", Time = ReminderTime });
        };
        _downloads.Changed += () =>
        {
            DownloadSmall.Text = Text.Bytes(_downloads.Items.Sum(d => d.Size));
            Refresh();
        };
        _downloads.Finished += path =>
        {
            if (!_hidden) Post(new(Text.DownloadDone, System.IO.Path.GetFileName(path), Text.ShowInFolder, null, null) { Glyph = "\uE896", Tapped = () => Shell.Explore($"/select,\"{path}\"") });
        };
        _levels = new LevelService(DispatcherQueue);
        _levels.Changed += ShowLevel;
        _sensors.Changed += OnSensorsChanged;
        _sensors.Started += use => { if (!_hidden) ShowSensor(use); };
        Settings.Changed += OnSettingsChanged;
    }

    DispatcherQueueTimer MakeTimer(int ms, Action action)
    {
        var t = DispatcherQueue.CreateTimer();
        t.Interval = TimeSpan.FromMilliseconds(ms);
        t.Tick += (_, _) => action();
        return t;
    }

    // ---- Window -----------------------------------------------------------------------------------------

    void ConfigureWindow()
    {
        SystemBackdrop = new TransparentBackdrop();
        var presenter = (OverlappedPresenter)AppWindow.Presenter;
        presenter.SetBorderAndTitleBar(false, false);
        presenter.IsResizable = false;

        long ex = Native.GetWindowLong(_hwnd, Native.GWL_EXSTYLE);
        Native.SetWindowLong(_hwnd, Native.GWL_EXSTYLE, (nint)((ex | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | Native.WS_EX_LAYERED) & ~Native.WS_EX_APPWINDOW));
        long style = Native.GetWindowLong(_hwnd, Native.GWL_STYLE);
        Native.SetWindowLong(_hwnd, Native.GWL_STYLE, (nint)(style & ~(Native.WS_CAPTION | Native.WS_THICKFRAME)));

        const int CornerPreference = 33, DoNotRound = 1, BorderColor = 34, ColorNone = unchecked((int)0xFFFFFFFE);
        Native.DwmSetWindowAttribute(_hwnd, CornerPreference, DoNotRound, 4);
        Native.DwmSetWindowAttribute(_hwnd, BorderColor, ColorNone, 4);
        // An empty blur region is what makes DWM honour the window's alpha channel.
        var none = Native.CreateRectRgn(-2, -2, -1, -1);
        Native.DwmEnableBlurBehindWindow(_hwnd, new Native.BLURBEHIND { Flags = 3, Enable = true, Region = none });
        Native.DeleteObject(none);
        Native.SetWindowSubclass(_hwnd, _proc, 1, 0);
    }

    nint WndProc(nint hwnd, uint msg, nint wp, nint lp, nuint id, nuint data)
    {
        switch (msg)
        {
            case Native.WM_MOUSEACTIVATE:
                return Native.MA_NOACTIVATE;
            case Native.WM_ERASEBKGND:
                const int BlackBrush = 4; // black with zero alpha, i.e. transparent
                Native.GetClientRect(hwnd, out var r);
                Native.FillRect(wp, r, Native.GetStockObject(BlackBrush));
                return 1;
            case Native.WM_DISPLAYCHANGE or Native.WM_DPICHANGED or Native.WM_SETTINGCHANGE:
                DispatcherQueue.TryEnqueue(Place);
                break;
        }
        Message?.Invoke(hwnd, msg, wp, lp);
        return Native.DefSubclassProc(hwnd, msg, wp, lp);
    }

    public void ShowIsland()
    {
        Place();
        AppWindow.Show(false);
        Native.KeepOnTop(_hwnd);
        Place(); // now that XAML is live, correct for the target screen's scale
    }

    void Place()
    {
        _monitor = Monitors.Find(Settings.Current.Monitor);
        Native.GetDpiForMonitor(_monitor, 0, out uint dpi, out _);
        _scale = dpi / 96.0;
        var work = Monitors.Info(_monitor).Work;
        int w = Px(CanvasW), h = Px(CanvasH);
        int x = work.Left + (work.Right - work.Left - w) / 2, y = work.Top + (Notch ? 0 : Px(Settings.Current.TopGap));
        Native.GetWindowRect(_hwnd, out var now);
        if (now.Left != x || now.Top != y || now.Right - now.Left != w || now.Bottom - now.Top != h)
            Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, x, y, w, h, Native.SWP_NOACTIVATE | Native.SWP_FRAMECHANGED);
        SetRegion(Shape(_view ?? View.Clock));
        ClearSurface();
    }

    int Px(double dip) => (int)Math.Round(dip * _scale);

    void SetRegion((double W, double H, double R) s)
    {
        if (Notch) { SetNotchRegion(s); return; }
        // Two spare pixels so the soft edge of the shape is not cut off.
        double left = (CanvasW - s.W) / 2;
        int d = Px(s.R * 2); // rounded, so clicks beside the corners pass too
        Native.SetWindowRgn(_hwnd, Native.CreateRoundRectRgn(Px(left) - 2, -2, Px(left + s.W) + 3, Px(s.H) + 3, d, d), false);
    }

    /// <summary>A notch hangs from the edge of the screen instead of floating below it.</summary>
    static bool Notch => Settings.Current.Notch;

    void SetNotchRegion((double W, double H, double R) s)
    {
        double left = (CanvasW - s.W) / 2;
        int d = Px(s.R * 2);
        Native.SetWindowRgn(_hwnd, Native.CreateRoundRectRgn(Px(left) - 2, -d, Px(left + s.W) + 3, Px(s.H) + 3, d, d), false);
    }

    bool CursorInside()
    {
        if (_view is not { } view) return false;
        var s = Shape(view);
        Native.GetCursorPos(out var p);
        Native.GetWindowRect(_hwnd, out var w);
        double x = (p.X - w.Left) / _scale - (CanvasW - s.W) / 2, y = (p.Y - w.Top) / _scale;
        return x >= -2 && x <= s.W + 2 && y >= -2 && y <= s.H + 2;
    }

    // ---- State ------------------------------------------------------------------------------------------

    (double W, double H, double R) Shape(View v) => v switch
    {
        View.Clock => (92 + DotRoom, 34, 17),
        View.Media => (236 + DotRoom, 34, 17),
        View.TimerSmall => ((_countdown.Left.TotalHours >= 1 ? 124 : 104) + DotRoom, 34, 17),
        View.DownloadSmall => (124 + DotRoom, 34, 17),
        View.Level => (236 + DotRoom, 34, 17),
        View.ClockOpen => (Math.Max(300, TabsWidth), 128, 34),
        View.MediaOpen => (Math.Max(380, TabsWidth), 198, 36),
        View.Page => (Math.Max(_open!.Size.W, TabsWidth), _open.Size.H, 34),
        _ => (380, 84, 32),
    };

    /// <summary>The resting island widens a little to make room for the camera and microphone dot.</summary>
    int DotRoom => _sensors.InUse.Count > 0 ? 20 : 0;

    View Wanted()
    {
        if (_levelTimer.IsRunning && !_hover) return View.Level; // brief, so even a notice can wait
        if (_note is not null) return View.Notification;
        if (_hover) return _open is not null ? View.Page : _media.HasMedia ? View.MediaOpen : View.ClockOpen;
        if (_countdown.Active) return View.TimerSmall;
        if (_downloads.Active && !_media.Playing) return View.DownloadSmall;
        bool stale = !_media.Playing && DateTime.UtcNow - _media.PausedAt > PausedMediaTime;
        return _media.HasMedia && !stale ? View.Media : View.Clock;
    }

    static bool IsResting(View v) => v is View.Clock or View.Media or View.TimerSmall or View.DownloadSmall or View.Level;
    static bool IsOpen(View v) => !IsResting(v) && v != View.Notification;

    void AddPage(IIslandPage page)
    {
        var element = (FrameworkElement)page;
        element.VerticalAlignment = VerticalAlignment.Top;
        element.HorizontalAlignment = HorizontalAlignment.Center;
        PageHost.Children.Add(element);
        var tab = new Button { Style = (Style)Root.Resources["Tab"], Content = new FontIcon { Glyph = page.Glyph, FontSize = 15 } };
        tab.Click += (_, _) => Open(page);
        Tabs.Children.Insert(1 + _pages.Count, tab);
        _pages.Add((page, tab));
    }

    void Open(IIslandPage? page)
    {
        _open = page;
        Refresh();
    }

    static bool TakesFiles => Settings.Current.Tray || Settings.Current.Shortcuts;

    bool IsOver(FrameworkElement e, int x, int y)
    {
        Native.GetWindowRect(_hwnd, out var w);
        var at = e.TransformToVisual(Root).TransformPoint(default);
        double left = (x - w.Left) / _scale - at.X, top = (y - w.Top) / _scale - at.Y;
        return left >= 0 && left < e.ActualWidth && top >= 0 && top < e.ActualHeight;
    }

    void OnHome(object sender, RoutedEventArgs e) => Open(null);

    /// <summary>Turning the wheel over the tabs walks through the pages.</summary>
    void OnTabsWheel(object sender, PointerRoutedEventArgs e)
    {
        List<IIslandPage?> all = [null, .. _pages.Where(p => p.Page.Available).Select(p => p.Page)];
        int step = e.GetCurrentPoint(Tabs).Properties.MouseWheelDelta < 0 ? 1 : -1;
        Open(all[Math.Clamp(all.IndexOf(_open) + step, 0, all.Count - 1)]);
        e.Handled = true;
    }

    /// <summary>What the tab strip needs, so a page is never narrower than it.</summary>
    double TabsWidth => 38 * (2 + _pages.Count(p => p.Page.Available) + (_sensors.InUse.Count > 0 ? 1 : 0)) + 26;

    void UpdateTabs()
    {
        if (_open?.Available == false) _open = null;
        SensorButton.Visibility = _sensors.InUse.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        HomeIcon.Glyph = _media.HasMedia ? "\uE8D6" : "\uE823";
        Mark(HomeTab, _open is null);
        foreach (var (page, tab) in _pages)
        {
            tab.Visibility = page.Available ? Visibility.Visible : Visibility.Collapsed;
            Mark(tab, page == _open);
        }

        void Mark(Button tab, bool selected) => (tab.Opacity, tab.Background) = (selected ? 1 : 0.6, selected ? _selectedTab : _plainTab);
    }

    readonly SolidColorBrush _selectedTab = new(Windows.UI.Color.FromArgb(38, 255, 255, 255)), _plainTab = new(Microsoft.UI.Colors.Transparent);

    void Refresh()
    {
        if (!_ready) return;
        if (_hover) UpdateTabs();
        var next = Wanted();
        var page = next == View.Page ? _open : null;
        bool same = next == _view && page == _last;
        if (same && Shape(next) == _size) return;
        var last = _view;
        var from = _size ?? Shape(next);
        (_view, _last) = (next, page);
        _size = Shape(next);
        SetResting(IsResting(next));
        if (next == View.ClockOpen) ClockExpanded.Width = _size.Value.W;
        if (next == View.MediaOpen) MediaExpanded.Width = _size.Value.W;
        if (page is FrameworkElement element) (element.Width, element.Height) = (page.Size.W, page.Size.H - PageHost.Margin.Top);
        foreach (var (p, _) in _pages) p.Show(p == page);
        if (next == View.MediaOpen) UpdateProgress();

        var to = Shape(next);
        // While moving, the region has to cover both shapes plus the spring's overshoot.
        SetRegion((Math.Min(CanvasW, Math.Max(to.W, from.W) + 40), Math.Min(CanvasH, Math.Max(to.H, from.H) + 24), 0));
        _settle.Stop();
        _settle.Start();

        bool growing = last is null || to.W * to.H >= from.W * from.H;
        MoveShape(to, growing, last is null);
        MoveMediaParts(next, growing, last is null);
        MoveDot(next, growing);
        if (same) return; // same content, only more or less room
        foreach (var (view, layer) in _layers) Fade(layer, next == view);
        foreach (var (p, _) in _pages) Fade((FrameworkElement)p, p == page);
        Fade(Tabs, IsOpen(next), false);
        UpdateBars();
    }

    /// <summary>
    /// The resting island lets clicks through, so it gets no pointer events and the cursor is polled instead.
    /// It opens only when the cursor lingers; clicking what lies underneath keeps it closed until the cursor leaves.
    /// </summary>
    void OnHoverTick()
    {
        const int LeftButton = 1, RightButton = 2;
        bool clicked = ((Native.GetAsyncKeyState(LeftButton) | Native.GetAsyncKeyState(RightButton)) & 0x8001) != 0;
        bool inside = CursorInside();
        bool down = (Native.GetAsyncKeyState(LeftButton) & 0x8000) != 0;
        if (!inside) (_clickedThrough, _pressedOutside, _dragTicks) = (false, down, 0);
        else if (_resting && down && _pressedOutside && !_clickedThrough && TakesFiles)
        {
            // Something is being dragged onto the island, though it may turn out to be a text selection.
            if (++_dragTicks >= DragTicks) OfferDrop();
            return;
        }
        else if (clicked && _resting) _clickedThrough = true;
        if (_offered != 0 && Environment.TickCount64 - _offered > OfferTime)
        {
            _offered = 0; // no files arrived
            (_hover, _clickedThrough, _changing) = (false, true, 0);
            Refresh();
            return;
        }

        if (_offered != 0) Native.NudgeMouse();

        bool wanted = inside && (_hover || (!_clickedThrough && !CoveredAtCursor()));
        if (wanted == _hover) { _changing = 0; return; }
        if (++_changing < (wanted && _resting ? OpenTicks : CloseTicks)) return;
        _changing = 0;
        _hover = wanted;
        if (wanted) _open = _view switch { View.TimerSmall => _timerPage, View.DownloadSmall => _downloadsPage, _ => null }; // open what the resting island shows
        Refresh();
    }

    /// <summary>
    /// A resting island is invisible to drag and drop, so it opens when something is dragged over it and closes again
    /// if that was not a file.
    /// </summary>
    void OfferDrop()
    {
        _dragTicks = 0;
        if (Native.IsMovingWindow() || CoveredAtCursor()) { _clickedThrough = true; return; }
        _offered = Environment.TickCount64;
        (_hover, _open) = (true, _trayPage.Available ? _trayPage : _shortcutsPage);
        Refresh();
    }

    /// <summary>True when another window, such as an open menu, lies over the island at the cursor.</summary>
    bool CoveredAtCursor()
    {
        const uint Above = 3;
        const int Cloaked = 14;
        Native.GetCursorPos(out var p);
        for (nint w = Native.GetWindow(_hwnd, Above); w != 0; w = Native.GetWindow(w, Above))
        {
            if (!Native.IsWindowVisible(w) || (Native.GetWindowLong(w, Native.GWL_EXSTYLE) & Native.WS_EX_TRANSPARENT) != 0) continue;
            if (Native.DwmGetWindowAttribute(w, Cloaked, out int cloaked, 4) == 0 && cloaked != 0) continue;
            Native.GetWindowRect(w, out var r);
            if (p.X >= r.Left && p.X < r.Right && p.Y >= r.Top && p.Y < r.Bottom) return true;
        }
        return false;
    }

    /// <summary>Resting, the island is only a picture and clicks land on the window below it.</summary>
    void SetResting(bool resting)
    {
        if (resting == _resting) return;
        _resting = resting;
        long ex = Native.GetWindowLong(_hwnd, Native.GWL_EXSTYLE);
        ex = resting ? ex | Native.WS_EX_TRANSPARENT : ex & ~Native.WS_EX_TRANSPARENT;
        Native.SetWindowLong(_hwnd, Native.GWL_EXSTYLE, (nint)ex);
        if (!resting) ClearSurface(); // lost when another program takes a picture of the window
    }

    /// <summary>
    /// Clicks only reach other programs through a layered window, and such a window shows its GDI surface behind
    /// the composed content, white by default. Hand it one with an alpha of 1 in 255: invisible, but unlike
    /// a fully transparent one it still receives clicks while the island is open.
    /// </summary>
    void ClearSurface()
    {
        Native.GetWindowRect(_hwnd, out var r);
        var size = new Native.POINT { X = r.Right - r.Left, Y = r.Bottom - r.Top };
        var origin = new Native.POINT();
        nint dc = Native.CreateCompatibleDC(0);
        var header = new Native.BITMAPINFOHEADER { Size = 40, Width = size.X, Height = size.Y, Planes = 1, BitCount = 32 };
        nint bitmap = Native.CreateDIBSection(dc, header, 0, out nint bits, 0, 0);
        var pixels = new int[size.X * size.Y];
        Array.Fill(pixels, 0x01000000);
        System.Runtime.InteropServices.Marshal.Copy(pixels, 0, bits, pixels.Length);
        nint old = Native.SelectObject(dc, bitmap);
        const uint PerPixelAlpha = 2;
        const int SourceAlpha = 0x01FF0000; // AC_SRC_ALPHA, constant alpha 255
        if (!Native.UpdateLayeredWindow(_hwnd, 0, 0, size, dc, origin, 0, SourceAlpha, PerPixelAlpha))
            Log.Write(new System.ComponentModel.Win32Exception());
        Native.SelectObject(dc, old);
        Native.DeleteObject(bitmap);
        Native.DeleteDC(dc);
    }

    void OnTick()
    {
        UpdateClock();
        CheckForeground();
        if (Settings.Current.System) _power.Check();
        if (Settings.Current.Updates) _updater.Tick();
        if (_hidden) return;
        if (_view == View.MediaOpen) UpdateProgress();
        if (_note is not null && !_hover && DateTime.UtcNow > _noteUntil) { _note = null; NextNotification(); }
        Refresh();
    }

    void CheckForeground()
    {
        var fg = Native.GetForegroundWindow();
        bool full = Settings.Current.HideInFullscreen && Monitors.IsFullscreen(fg, _monitor);
        if (full != _hidden)
        {
            _hidden = full;
            if (full) { _hover = false; _hoverTimer.Stop(); _note = null; _queue.Clear(); Refresh(); }
            else { _hoverTimer.Start(); NextNotification(); }
            UpdateBars();
            Native.ShowWindow(_hwnd, full ? Native.SW_HIDE : Native.SW_SHOWNOACTIVATE);
        }
        bool lost = (Native.GetWindowLong(_hwnd, Native.GWL_EXSTYLE) & Native.WS_EX_TOPMOST) == 0;
        if ((lost || (fg != _lastForeground && fg != _hwnd)) && !full)
        {
            // Another always-on-top window may have been raised over the island.
            _lastForeground = fg;
            Native.KeepOnTop(_hwnd);
        }
    }

    void ApplyTheme()
    {
        Root.Background = new SolidColorBrush(Theme.Background);
        if (_notch == Notch) return;
        _notch = Notch;
        _size = null; // same content, another outline
        Refresh();
    }

    void OnSettingsChanged()
    {
        ApplyText();
        ApplyTheme();
        UpdateClock(true);
        Place();
        UpdateBars();
        _clipboard.Enable(Settings.Current.Clipboard);
        _calendar.Update();
        _downloads.Enable(Settings.Current.Downloads);
        _sensors.Enable(Settings.Current.Sensors);
        _levels.Enable(Settings.Current.Levels);
        _power.Enable(Settings.Current.System);
        _extensions.Update();
        if (Settings.Current.ShowNotifications) _notifications.Start(); else _notifications.Stop();
        WindowsBanners.Sync();
    }

    // ---- Motion -----------------------------------------------------------------------------------------

    void OnLoaded(object sender, RoutedEventArgs e)
    {
        var visual = ElementCompositionPreview.GetElementVisual(Root);
        _compositor = visual.Compositor;
        _shape = _compositor.CreateRoundedRectangleGeometry(); // one geometry drives both the clip and the outline
        visual.Clip = _compositor.CreateGeometricClip(_shape);

        var line = _compositor.CreateSpriteShape(_shape);
        line.StrokeBrush = _compositor.CreateColorBrush(Windows.UI.Color.FromArgb(38, 255, 255, 255));
        line.StrokeThickness = 1.5f;
        var shape = _compositor.CreateShapeVisual();
        shape.Size = new Vector2((float)CanvasW, (float)CanvasH);
        shape.Shapes.Add(line);
        ElementCompositionPreview.SetElementChildVisual(OutlineHost, shape);

        foreach (var layer in _layers.Select(l => l.Layer).Concat(_pages.Select(p => (FrameworkElement)p.Page)).Concat([Tabs, Cover, Bars, SensorDot]))
        {
            ElementCompositionPreview.SetIsTranslationEnabled(layer, true);
            var v = ElementCompositionPreview.GetElementVisual(layer);
            v.Opacity = 0;
            layer.IsHitTestVisible = false;
        }
        UpdateClock(true);
        _drop = new DropTarget(_hwnd) { Accepts = () => TakesFiles && !DragSource.Active };
        _drop.Over += (x, y) =>
        {
            _offered = 0;
            // Holding files over one of the two tabs that take them opens it.
            foreach (var (page, tab) in _pages)
                if (page is TrayPage or ShortcutsPage && page != _open && page.Available && IsOver(tab, x, y)) { Open(page); return; }
            if (_open is not (TrayPage or ShortcutsPage)) Open(_trayPage.Available ? _trayPage : _shortcutsPage);
        };
        _drop.Dropped += (paths, loose) =>
        {
            if (_open is ShortcutsPage) _shortcutsPage.Add(paths); else _tray.Add(paths, loose);
        };
        _ready = true;
        _extensions.Reload();
        Refresh();
        _clipboard.Enable(Settings.Current.Clipboard);
        _calendar.Update();
        _downloads.Enable(Settings.Current.Downloads);
        _sensors.Enable(Settings.Current.Sensors);
        _levels.Enable(Settings.Current.Levels);
        _power.Enable(Settings.Current.System);
        _tick.Start();
        _hoverTimer.Start();
#if DEBUG
        // DINAMIK_PAGE=Clipboard keeps that page open without the mouse, for screenshots.
        if (Environment.GetEnvironmentVariable("DINAMIK_PAGE") is { Length: > 0 } id && (id == "Home" || _pages.Exists(p => p.Page.Id == id))) { _hoverTimer.Stop(); _hover = true; Open(_pages.Find(p => p.Page.Id == id).Page); }
#endif
        _ = StartServicesAsync();
    }

    async Task StartServicesAsync()
    {
        try { await _media.StartAsync(); } catch (Exception e) { Log.Write(e); }
        if (!Settings.Current.ShowNotifications) { WindowsBanners.Sync(); return; }
        if (!NotificationService.Allowed) await NotificationService.RequestAsync();
        _notifications.Start();
        await Task.Run(WindowsBanners.Sync);
    }

    // Opening is lively, closing is calmer: bounce on the way in would look like a mistake.
    const float OpenDamping = 0.68f, CloseDamping = 0.86f;
    static readonly TimeSpan OpenPeriod = TimeSpan.FromMilliseconds(62), ClosePeriod = TimeSpan.FromMilliseconds(56);

    void Spring(CompositionObject target, string property, Vector2 value, bool open)
    {
        var a = _compositor.CreateSpringVector2Animation();
        a.FinalValue = value;
        a.DampingRatio = open ? OpenDamping : CloseDamping;
        a.Period = open ? OpenPeriod : ClosePeriod;
        target.StartAnimation(property, a);
    }

    void Spring(CompositionObject target, string property, Vector3 value, bool open)
    {
        var a = _compositor.CreateSpringVector3Animation();
        a.FinalValue = value;
        a.DampingRatio = open ? OpenDamping : CloseDamping;
        a.Period = open ? OpenPeriod : ClosePeriod;
        target.StartAnimation(property, a);
    }

    void MoveShape((double W, double H, double R) s, bool open, bool instant)
    {
        float above = Notch ? (float)s.R : 0; // the upper corners lie outside the window
        var offset = new Vector2((float)(CanvasW - s.W) / 2, -above);
        var size = new Vector2((float)s.W, (float)s.H + above);
        var radius = new Vector2((float)s.R);
        if (instant || !_animate)
        {
            (_shape.Offset, _shape.Size, _shape.CornerRadius) = (offset, size, radius);
            return;
        }
        Spring(_shape, "Offset", offset, open);
        Spring(_shape, "Size", size, open);
        Spring(_shape, "CornerRadius", radius, open);
    }

    /// <summary>Cover and sound bars fly between their resting and open places.</summary>
    void MoveMediaParts(View view, bool open, bool instant)
    {
        bool visible = view is View.Media or View.MediaOpen;
        Fade(Cover, visible, false);
        Fade(Bars, visible, false);
        if (!visible) return;
        var s = Shape(view);
        float left = (float)(CanvasW - s.W) / 2;
        bool big = view == View.MediaOpen;
        Move(Cover, big ? new(left + 20, 52, 0) : new(left + 6, 5, 0), big ? 1f : 24f / 60f);
        Move(Bars, big ? new(left + (float)s.W - 48, 73, 0) : new(left + (float)s.W - 34 - DotRoom * 0.6f, 8, 0), 1f);

        void Move(UIElement e, Vector3 to, float scale)
        {
            var v = ElementCompositionPreview.GetElementVisual(e);
            if (instant || !_animate)
            {
                v.Properties.InsertVector3("Translation", to);
                v.Scale = new Vector3(scale, scale, 1);
                return;
            }
            Spring(v, "Translation", to, open);
            Spring(v, "Scale", new Vector3(scale, scale, 1), open);
        }
    }

    void MoveDot(View view, bool open)
    {
        bool visible = IsResting(view) && _sensors.InUse.Count > 0;
        var v = ElementCompositionPreview.GetElementVisual(SensorDot);
        bool appears = visible && !_dotShown;
        _dotShown = visible;
        Fade(SensorDot, visible, false);
        if (!visible) return;
        var to = new Vector3((float)(CanvasW + Shape(view).W) / 2 - 19, 13.5f, 0);
        if (appears || !_animate) v.Properties.InsertVector3("Translation", to);
        else Spring(v, "Translation", to, open);
    }

    void Fade(FrameworkElement e, bool show, bool rise = true)
    {
        var v = ElementCompositionPreview.GetElementVisual(e);
        bool interactive = show && e != Cover && e != Bars && e != SensorDot;
        if (e.IsHitTestVisible == interactive && rise && !show) return; // already gone
        e.IsHitTestVisible = interactive;
        if (!_animate) { v.Opacity = show ? 1 : 0; return; }

        var a = _compositor.CreateScalarKeyFrameAnimation();
        a.InsertKeyFrame(1, show ? 1 : 0);
        a.Duration = TimeSpan.FromMilliseconds(show ? 220 : 90);
        if (show) { a.DelayTime = TimeSpan.FromMilliseconds(rise ? 70 : 0); }
        v.StartAnimation("Opacity", a);
        if (!rise || !show) return;
        v.CenterPoint = new Vector3((float)e.ActualWidth / 2, 0, 0);
        v.Scale = new Vector3(0.9f, 0.9f, 1);
        Spring(v, "Scale", Vector3.One, true);
    }

    // ---- Sound bars -------------------------------------------------------------------------------------

    void BuildBars()
    {
        for (int i = 0; i < 5; i++)
        {
            var bar = new Rectangle { Width = 2.5, Height = 18, RadiusX = 1.25, RadiusY = 1.25, Fill = new SolidColorBrush(MediaService.DefaultAccent) };
            _bars.Add(bar);
            Bars.Children.Add(bar);
            var v = ElementCompositionPreview.GetElementVisual(bar);
            v.CenterPoint = new Vector3(1.25f, 9, 0);
            v.Scale = new Vector3(1, 0.2f, 1);
        }
    }

    void UpdateBars()
    {
        if (!_ready) return;
        bool move = _animate && Settings.Current.Equalizer && _media.Playing && !_hidden && (_view is View.Media or View.MediaOpen);
        if (move == _barTimer.IsRunning) return;
        if (move) { _barTimer.Start(); return; }
        _barTimer.Stop();
        foreach (var bar in _bars)
        {
            var rest = _compositor.CreateScalarKeyFrameAnimation();
            rest.InsertKeyFrame(1, 0.2f);
            rest.Duration = TimeSpan.FromMilliseconds(250);
            ElementCompositionPreview.GetElementVisual(bar).StartAnimation("Scale.Y", rest);
        }
    }

    /// <summary>
    /// Endless compositor animations redraw at the screen's full rate, which cost 2% CPU at 144 Hz.
    /// Twenty steps a second look the same on bars this small.
    /// </summary>
    void StepBars()
    {
        double t = Environment.TickCount64 / 1000.0;
        for (int i = 0; i < _bars.Count; i++)
        {
            double wave = Math.Sin(t * (5.1 + i * 0.7) + i * 1.9) * 0.6 + Math.Sin(t * (8.3 - i * 0.9) + i * 0.8) * 0.4;
            ElementCompositionPreview.GetElementVisual(_bars[i]).Scale = new Vector3(1, (float)(0.6 + wave * 0.38), 1);
        }
    }

    // ---- Content ----------------------------------------------------------------------------------------

    void ApplyText()
    {
        void Name(DependencyObject o, string s) { AutomationProperties.SetName(o, s); }
        Name(SettingsButton, Text.Settings_);
        Name(HomeTab, Text.Home);
        foreach (var (page, tab) in _pages) Name(tab, page.Title);
        Name(PreviousButton, Text.Previous);
        Name(NextButton, Text.Next);
        Name(PlayButton, Text.PlayPause);
    }

    int _minute = -1;
    void UpdateClock(bool force = false)
    {
        var now = DateTime.Now;
        if (now.Minute == _minute && !force) return;
        _minute = now.Minute;
        ClockSmall.Text = ClockBig.Text = now.ToString("t", System.Globalization.CultureInfo.CurrentCulture);
        DateText.Text = now.ToString(Text.Culture.Name == "tr-TR" ? "d MMMM dddd" : "dddd, MMMM d", Text.Culture);
        _calendar.Remind();
        UpdateNextEvent();
    }

    /// <summary>The next event of the coming day, beside the clock.</summary>
    void UpdateNextEvent()
    {
        var now = DateTime.Now;
        var next = _calendar.Entries.FirstOrDefault(e => !e.AllDay && e.Start > now && e.Start - now < TimeSpan.FromHours(24));
        NextEvent.Visibility = next is null ? Visibility.Collapsed : Visibility.Visible;
        if (next is null) return;
        string time = next.Start.ToString("t", System.Globalization.CultureInfo.CurrentCulture);
        NextTime.Text = next.Start.Date == now.Date ? time : $"{Text.Day(next.Start.Date, now)} {time}";
        NextTitle.Text = next.Title.Length > 0 ? next.Title : Text.Untitled;
    }

    async void OnTrackChanged()
    {
        TitleText.Text = TitleSmall.Text = _media.Title.Length > 0 ? _media.Title : Text.UnknownTitle;
        ArtistText.Text = _media.Artist;
        UpdateLike();
        foreach (var bar in _bars) ((SolidColorBrush)bar.Fill).Color = _media.Accent;
        Refresh();
        UpdateBars();
        UpdateProgress();
        var cover = _media.Cover;
        CoverFallback.Visibility = cover is null ? Visibility.Visible : Visibility.Collapsed;
        if (cover is null) { CoverImage.ImageSource = null; return; }
        try
        {
            var image = new BitmapImage { DecodePixelWidth = Px(60) };
            await image.SetSourceAsync(cover.CloneStream());
            if (cover == _media.Cover) CoverImage.ImageSource = image;
        }
        catch (Exception e) { Log.Write(e); CoverFallback.Visibility = Visibility.Visible; }
    }

    void UpdateLike()
    {
        bool liked = _favorites.Find(_media.Title, _media.Artist) is not null;
        LikeIcon.Glyph = liked ? "\uEB52" : "\uEB51";
        if (liked) LikeIcon.Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 255, 69, 58)); else LikeIcon.ClearValue(IconElement.ForegroundProperty);
        AutomationProperties.SetName(LikeButton, liked ? Text.Unlike : Text.Like);
    }

    async void OnLike(object s, RoutedEventArgs e)
    {
        if (_favorites.Find(_media.Title, _media.Artist) is { } known) _favorites.Remove(known);
        else await _favorites.AddAsync(_media.Title, _media.Artist, _media.App, _media.Cover);
    }

    void OnPlaybackChanged()
    {
        PlayIcon.Glyph = _media.Playing ? "\uF8AE" : "\uF5B0";
        NextButton.IsEnabled = _media.CanNext;
        PreviousButton.IsEnabled = _media.CanPrevious;
        UpdateProgress();
        Refresh();
        UpdateBars();
    }

    void UpdateProgress()
    {
        var (position, total) = (_media.Position, _media.Duration);
        bool known = total > TimeSpan.Zero;
        Timeline.Opacity = known ? 1 : 0.35;
        Elapsed.Text = known ? Format(position) : "–:––";
        Remaining.Text = known ? "-" + Format(total - position) : "–:––";
        Progress.Width = known ? Math.Max(0, SeekBar.ActualWidth * (position / total)) : 0;
        static string Format(TimeSpan t) => t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");
    }

    async void OnPlay(object s, RoutedEventArgs e) => await _media.ToggleAsync();
    async void OnNext(object s, RoutedEventArgs e) => await _media.NextAsync();
    async void OnPrevious(object s, RoutedEventArgs e) => await _media.PreviousAsync();
    void OnSettings(object s, RoutedEventArgs e) => SettingsRequested?.Invoke();

    async void OnSeek(object s, PointerRoutedEventArgs e)
    {
        if (!_media.CanSeek || _media.Duration <= TimeSpan.Zero || SeekBar.ActualWidth <= 0) return;
        double part = Math.Clamp(e.GetCurrentPoint(SeekBar).Position.X / SeekBar.ActualWidth, 0, 1);
        Progress.Width = SeekBar.ActualWidth * part;
        await _media.SeekAsync(_media.Duration * part);
    }

    void ShowPower(string what, string glyph)
    {
        if (_hidden) return;
        string body = !_power.Plugged && _power.Left is { } left ? Text.TimeLeft(left) : "";
        Post(new(what, $"{Text.Battery} {(_power.Percent!.Value / 100.0).ToString("P0", Text.Culture)}", body, null, null) { Glyph = glyph, Time = SensorTime });
    }

    void ShowLevel(Level level, int value, bool muted)
    {
        if (_hidden || _hover) return;
        LevelIcon.Glyph = level == Level.Brightness ? "\uE706" : muted || value == 0 ? "\uE74F" : value < 34 ? "\uE993" : value < 67 ? "\uE994" : "\uE995";
        LevelFill.Width = 142 * value / 100.0;
        LevelFill.Opacity = muted ? 0.4 : 1;
        LevelText.Text = value.ToString();
        _levelTimer.Stop();
        _levelTimer.Start();
        Refresh();
    }

    // ---- Camera and microphone --------------------------------------------------------------------------

    static readonly SolidColorBrush CameraColor = new(Windows.UI.Color.FromArgb(255, 48, 209, 88)), MicrophoneColor = new(Windows.UI.Color.FromArgb(255, 255, 159, 10));

    void OnSensorsChanged()
    {
        if (_sensors.InUse.Count > 0)
        {
            bool camera = _sensors.InUse.Any(u => u.Sensor == Sensor.Camera); // the more sensitive one decides
            SensorDot.Fill = SensorIcon.Foreground = camera ? CameraColor : MicrophoneColor;
            SensorIcon.Glyph = Glyph(camera ? Sensor.Camera : Sensor.Microphone);
            AutomationProperties.SetName(SensorButton, string.Join(", ", _sensors.InUse.Select(u => $"{Text.SensorOn(u.Sensor)}: {u.App}")));
        }
        Refresh();
    }

    static string Glyph(Sensor s) => s == Sensor.Camera ? "\uE722" : "\uE720";

    void ShowSensor(SensorUse use) => Post(new(Text.SensorOn(use.Sensor), use.App, "", null, null) { Glyph = Glyph(use.Sensor), Time = SensorTime });

    void OnSensor(object s, RoutedEventArgs e)
    {
        foreach (var use in _sensors.InUse) ShowSensor(use);
    }

    // ---- Notifications ----------------------------------------------------------------------------------

    /// <summary>Shows one of Dinamik's own notices. In full screen it waits until the island is back.</summary>
    void Post(IslandNotification notice)
    {
        _queue.Enqueue(notice);
        NextNotification();
    }

    async void NextNotification()
    {
        if (_hidden || _note is not null || !_queue.TryDequeue(out var n)) { Refresh(); return; }
        _note = n;
        _noteUntil = DateTime.UtcNow + (n.Time ?? NotificationTime);
        NoteApp.Text = n.App;
        NoteApp.Visibility = n.App.Length > 0 && n.App != n.Title ? Visibility.Visible : Visibility.Collapsed;
        NoteTitle.Text = n.Title.Length > 0 ? n.Title : Text.NewNotification;
        NoteBody.Text = n.Body;
        NoteBody.Visibility = n.Body.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        NoteIcon.Source = null;
        NoteFallback.Glyph = n.Glyph;
        NoteFallback.Visibility = Visibility.Visible;
        Refresh();
        if (n.Icon is null) return;
        try
        {
            var image = new BitmapImage();
            await image.SetSourceAsync(n.Icon);
            if (_note != n) return;
            NoteIcon.Source = image;
            NoteFallback.Visibility = Visibility.Collapsed;
        }
        catch (Exception e) { Log.Write(e); }
    }

    void OnNotificationTapped(object s, TappedRoutedEventArgs e)
    {
        if (_note is not { } n) return;
        _note = null;
        n.Tapped?.Invoke();
        if (!string.IsNullOrEmpty(n.AppId)) Shell.Explore($"\"shell:AppsFolder\\{n.AppId}\"");
        NextNotification();
    }
}
