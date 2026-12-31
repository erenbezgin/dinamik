using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Dinamik;

public sealed partial class SettingsWindow : Window
{
    readonly CalendarService _calendar;
    readonly ExtensionService _extensions;
    readonly Updater _updater;
    readonly TextBlock _updateStatus = new() { VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxWidth = 330 };
    readonly Button _updateButton = new();
    TextBlock? _calendarStatus;

    internal SettingsWindow(CalendarService calendar, ExtensionService extensions, Updater updater)
    {
        (_calendar, _extensions, _updater) = (calendar, extensions, updater);
        extensions.Reload();
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleArea);
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "Dinamik.ico"));
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        var monitor = Native.MonitorFromWindow(hwnd, 2);
        Native.GetDpiForMonitor(monitor, 0, out uint dpi, out _);
        var work = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        int w = Math.Min(work.Width, (int)(620 * dpi / 96)), h = Math.Min(work.Height, (int)(830 * dpi / 96));
        AppWindow.MoveAndResize(new(work.X + (work.Width - w) / 2, work.Y + (work.Height - h) / 2, w, h));
        Build();
        calendar.Changed += UpdateCalendarStatus;
        updater.Changed += ShowUpdate;
        _updateButton.Click += OnUpdate;
        Closed += (_, _) =>
        {
            calendar.Changed -= UpdateCalendarStatus;
            updater.Changed -= ShowUpdate;
        };
        // The first switch takes focus and scrolls itself to the top edge, hiding the heading above it.
        Scroller.Loaded += (_, _) => DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => Scroller.ChangeView(null, 0, null, true));
    }

    void Build()
    {
        var s = Settings.Current;
        Title = WindowTitle.Text = "Dinamik · " + Text.Settings_;
        Panel.Children.Clear();

        Header(Text.General);
        Row("\uE7E8", Text.StartWithWindows, Text.StartWithWindowsHint, Toggle(Settings.StartWithWindows, on => Settings.StartWithWindows = on));
        bool blocked = s.ShowNotifications && !NotificationService.Allowed;
        var note = Toggle(s.ShowNotifications, async on =>
        {
            if (on) await NotificationService.RequestAsync();
            Settings.Update(x => x.ShowNotifications = on);
            Build();
        });
        Row("\uEA8F", Text.Notifications, Text.NotificationsHint, note);
        if (blocked)
        {
            var link = new HyperlinkButton { Content = Text.NotificationsDenied, Margin = new Thickness(44, 0, 0, 4) };
            link.Click += async (_, _) => await Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:privacy-notifications"));
            Panel.Children.Add(link);
        }
        if (s.ShowNotifications && !blocked)
            Row("\uE7ED", Text.Banners, Text.BannersHint, Toggle(WindowsBanners.Wanted, on => WindowsBanners.Wanted = on));
        Row("\uE740", Text.Fullscreen, Text.FullscreenHint, Toggle(s.HideInFullscreen, on => Settings.Update(x => x.HideInFullscreen = on)));
        Row("\uF2B7", Text.Language, Text.LanguageHint, Choice([("", Text.SystemLanguage), ("tr", "Türkçe"), ("en", "English")], s.Language, v =>
        {
            Settings.Update(x => x.Language = v);
            DispatcherQueue.TryEnqueue(Build);
        }));

        Row("\uE895", Text.Updates, Text.UpdatesHint, Toggle(s.Updates, on => Settings.Update(x => x.Updates = on)));
        (_updateButton.Parent as Panel)?.Children.Clear();
        Panel.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Margin = new Thickness(34, 0, 0, 4), Children = { _updateButton, _updateStatus } });
        ShowUpdate();

        Header(Text.Pages);
        Row("\uE71D", Text.Shortcuts, Text.ShortcutsHint, Toggle(s.Shortcuts, on => Settings.Update(x => x.Shortcuts = on)));
        Row("\uE8B7", Text.Tray, Text.TrayHint, Toggle(s.Tray, on => Settings.Update(x => x.Tray = on)));
        Row("\uE77F", Text.Clipboard, Text.ClipboardHint, Toggle(s.Clipboard, on => Settings.Update(x => x.Clipboard = on)));
        Row("\uE916", Text.Timer, Text.TimerHint, Toggle(s.Timer, on => Settings.Update(x => x.Timer = on)));
        Row("\uE787", Text.Calendar, Text.CalendarHint, Toggle(s.Calendar, on => { Settings.Update(x => x.Calendar = on); Build(); }));
        _calendarStatus = null;
        if (s.Calendar) CalendarLinkRow();
        Row("\uE753", Text.Weather, Text.WeatherHint, Toggle(s.Weather, on => { Settings.Update(x => x.Weather = on); Build(); }));
        if (s.Weather) Row("\uE707", Text.City, Text.CityHint, CityBox());
        Row("\uE896", Text.Downloads, Text.DownloadsHint, Toggle(s.Downloads, on => Settings.Update(x => x.Downloads = on)));
        Row("\uE9D9", Text.System, Text.SystemHint, Toggle(s.System, on => Settings.Update(x => x.System = on)));
        Row("\uE722", Text.Sensors, Text.SensorsHint, Toggle(s.Sensors, on => Settings.Update(x => x.Sensors = on)));
        Row("\uE767", Text.Levels, Text.LevelsHint, Toggle(s.Levels, on => Settings.Update(x => x.Levels = on)));

        Header(Text.Extensions);
        Panel.Children.Add(new TextBlock { Text = Text.ExtensionsHint, FontSize = 12, Opacity = 0.7, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 0, 0, 4) });
        foreach (var e in _extensions.Items)
            Row(e.Glyph, e.Name, e.Manifest.Description, Toggle(e.Enabled, on => Settings.Update(x =>
            {
                x.Extensions.RemoveAll(id => id.Equals(e.Id, StringComparison.OrdinalIgnoreCase));
                if (on) x.Extensions.Add(e.Id);
            })));
        var folder = new Button { Content = Text.OpenFolder };
        folder.Click += (_, _) =>
        {
            try { Shell.Open(Directory.CreateDirectory(ExtensionService.Folder).FullName); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { Log.Write(error); }
        };
        var again = new Button { Content = Text.LookAgain };
        again.Click += (_, _) => { _extensions.Reload(); Build(); };
        Panel.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 4, 0, 4), Children = { folder, again } });

        Header(Text.Appearance);
        var themes = Theme.Presets.Select(p => p.Id).Append(Theme.Accent).Append(Theme.Custom).Select(id => (id, Text.ThemeName(id))).ToList();
        Row("\uE790", Text.Theme, Text.ThemeHint, Choice(themes, s.Theme, v => { Settings.Update(x => x.Theme = v); DispatcherQueue.TryEnqueue(Build); }));
        if (s.Theme == Theme.Custom)
        {
            var picker = new ColorPicker
            {
                Color = Windows.UI.Color.FromArgb(255, (byte)(s.ThemeColor >> 16), (byte)(s.ThemeColor >> 8), (byte)s.ThemeColor), Margin = new Thickness(52, 4, 0, 8),
                IsAlphaEnabled = false, IsMoreButtonVisible = false, IsColorChannelTextInputVisible = false, IsHexInputVisible = true, HorizontalAlignment = HorizontalAlignment.Left,
            };
            picker.ColorChanged += (_, e) => Settings.Update(x => x.ThemeColor = e.NewColor.R << 16 | e.NewColor.G << 8 | e.NewColor.B);
            Panel.Children.Add(picker);
        }
        var clear = new Slider { Minimum = 0, Maximum = Settings.MaxTransparency, Value = s.Transparency, Width = 160 };
        clear.ValueChanged += (_, e) => Settings.Update(x => x.Transparency = (int)e.NewValue);
        Row("\uE727", Text.Transparency, Text.TransparencyHint, clear);
        var screens = new List<(string, string)> { ("", Text.PrimaryScreen) };
        screens.AddRange(Monitors.All().Select((m, i) => (m.Device, $"{Text.Screen} {i + 1}")));
        Row("\uE7F4", Text.Screen, Text.ScreenHint, Choice(screens, s.Monitor, v => Settings.Update(x => x.Monitor = v)));
        var gap = new Slider { Minimum = 0, Maximum = 40, Value = s.TopGap, Width = 160 };
        gap.IsEnabled = !s.Notch;
        gap.ValueChanged += (_, e) => Settings.Update(x => x.TopGap = (int)e.NewValue);
        Row("\uE90E", Text.Notch, Text.NotchHint, Toggle(s.Notch, on => { Settings.Update(x => x.Notch = on); gap.IsEnabled = !on; }));
        Row("\uE74A", Text.TopGap, Text.TopGapHint, gap);
        Row("\uE8D6", Text.Equalizer, Text.EqualizerHint, Toggle(s.Equalizer, on => Settings.Update(x => x.Equalizer = on)));

        var version = typeof(App).Assembly.GetName().Version!;
        Panel.Children.Add(new TextBlock { Text = $"Dinamik {version.ToString(3)}", FontSize = 12, Opacity = 0.6, Margin = new Thickness(2, 18, 0, 0) });
    }

    static AutoSuggestBox CityBox()
    {
        var box = new AutoSuggestBox { Width = 210, Text = Settings.Current.WeatherPlace?.Name.Split(',')[0] ?? "", PlaceholderText = Text.ChooseCity, DisplayMemberPath = nameof(Place.Name), TextMemberPath = nameof(Place.Name) };
        int typed = 0;
        box.TextChanged += async (_, e) =>
        {
            if (e.Reason != AutoSuggestionBoxTextChangeReason.UserInput) return;
            int mine = ++typed;
            string text = box.Text.Trim();
            if (text.Length == 0) { box.ItemsSource = null; Settings.Update(x => x.WeatherPlace = null); return; }
            await Task.Delay(350); // until typing pauses
            if (mine != typed || text.Length < 2) return;
            var found = await WeatherService.FindAsync(text);
            if (mine == typed) (box.ItemsSource, box.IsSuggestionListOpen) = (found, found.Count > 0);
        };
        box.QuerySubmitted += (_, e) =>
        {
            typed++;
            if ((e.ChosenSuggestion as Place ?? (box.ItemsSource as IReadOnlyList<Place>)?.FirstOrDefault()) is not { } place) return;
            Settings.Update(x => x.WeatherPlace = place);
            box.Text = place.Name.Split(',')[0];
        };
        return box;
    }

    void ShowUpdate()
    {
        var (state, found) = (_updater.State, _updater.Found);
        bool canInstall = found is not null;
        _updateButton.IsEnabled = state is not (UpdateState.Checking or UpdateState.Downloading);
        _updateButton.Content = canInstall ? Updater.Installed ? Text.UpdateInstall : Text.UpdateOpen : Text.UpdateCheck;
        _updateStatus.Text = state switch
        {
            UpdateState.Checking => Text.UpdateChecking,
            UpdateState.Current => Text.UpdateNone,
            UpdateState.Found => Text.UpdateFound(found!.Version),
            UpdateState.Downloading => Text.UpdateDownloading(_updater.Progress.ToString("P0", Text.Culture)),
            UpdateState.Failed => found is null ? Text.UpdateCheckFailed : Text.UpdateFailed,
            _ => "",
        };
    }

    async void OnUpdate(object sender, RoutedEventArgs e)
    {
        if (_updater.Found is null) await _updater.CheckAsync();
        else if (Updater.Installed) await _updater.InstallAsync();
        else Shell.Open(_updater.Found.Page);
    }

    void CalendarLinkRow()
    {
        string saved = CalendarService.Link;
        var box = new PasswordBox { Password = saved, Width = 190, PlaceholderText = Text.CalendarPlaceholder };
        void Save()
        {
            string text = box.Password.Trim();
            if (text == saved) return;
            if (text.Length > 0 && CalendarService.Normalize(text) is not { }) { (_calendarStatus!.Text, _calendarStatus.Visibility) = (Text.CalendarBadLink, Visibility.Visible); return; }
            saved = text.Length == 0 ? "" : CalendarService.Normalize(text)!;
            CalendarService.Link = saved;
        }
        box.LostFocus += (_, _) => Save();
        box.KeyDown += (_, e) => { if (e.Key == Windows.System.VirtualKey.Enter) Save(); };
        Row("\uE71B", Text.CalendarLink, Text.CalendarLinkHint, box);
        _calendarStatus = new TextBlock { FontSize = 12, Opacity = 0.7, Margin = new Thickness(52, 2, 0, 4), TextWrapping = TextWrapping.Wrap };
        Panel.Children.Add(_calendarStatus);
        UpdateCalendarStatus();
    }

    void UpdateCalendarStatus()
    {
        if (_calendarStatus is null) return;
        _calendarStatus.Text = _calendar.Status switch
        {
            CalendarService.State.Loading => Text.CalendarLoading,
            CalendarService.State.Failed => Text.CalendarFailed,
            CalendarService.State.Ready => Text.CalendarReady(_calendar.Upcoming(DateTime.Now).Count()),
            _ => "",
        };
        _calendarStatus.Visibility = _calendarStatus.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    void Header(string text) => Panel.Children.Add(new TextBlock
    {
        Text = text, Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"], Margin = new Thickness(2, 16, 0, 6),
    });

    void Row(string glyph, string title, string hint, FrameworkElement control)
    {
        var grid = new Grid { ColumnSpacing = 16, Padding = new Thickness(16, 12, 16, 12), MinHeight = 68, CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1) };
        grid.Background = (Brush)Application.Current.Resources["CardBackgroundFillColorDefaultBrush"];
        grid.BorderBrush = (Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"];
        grid.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new());
        grid.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = title, TextWrapping = TextWrapping.Wrap });
        text.Children.Add(new TextBlock { Text = hint, FontSize = 12, Opacity = 0.7, TextWrapping = TextWrapping.Wrap });
        control.VerticalAlignment = VerticalAlignment.Center;
        AutomationProperties.SetName(control, title);
        Grid.SetColumn(text, 1);
        Grid.SetColumn(control, 2);
        grid.Children.Add(new FontIcon { Glyph = glyph, FontSize = 18 });
        grid.Children.Add(text);
        grid.Children.Add(control);
        Panel.Children.Add(grid);
    }

    static ToggleSwitch Toggle(bool on, Action<bool> changed)
    {
        var t = new ToggleSwitch { IsOn = on, OnContent = "", OffContent = "", MinWidth = 0 };
        t.Toggled += (_, _) => changed(t.IsOn);
        return t;
    }

    static ComboBox Choice(IReadOnlyList<(string Value, string Label)> items, string selected, Action<string> changed)
    {
        var box = new ComboBox { MinWidth = 160 };
        foreach (var i in items) box.Items.Add(i.Label);
        int index = items.ToList().FindIndex(i => i.Value == selected);
        box.SelectedIndex = Math.Max(0, index);
        box.SelectionChanged += (_, _) => { if (box.SelectedIndex >= 0) changed(items[box.SelectedIndex].Value); };
        return box;
    }
}
