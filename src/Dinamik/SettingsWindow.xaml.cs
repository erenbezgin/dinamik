using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Dinamik;

public sealed partial class SettingsWindow : Window
{
    public SettingsWindow()
    {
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

        Header(Text.Pages);
        Row("\uE77F", Text.Clipboard, Text.ClipboardHint, Toggle(s.Clipboard, on => Settings.Update(x => x.Clipboard = on)));
        Row("\uE916", Text.Timer, Text.TimerHint, Toggle(s.Timer, on => Settings.Update(x => x.Timer = on)));

        Header(Text.Appearance);
        var screens = new List<(string, string)> { ("", Text.PrimaryScreen) };
        screens.AddRange(Monitors.All().Select((m, i) => (m.Device, $"{Text.Screen} {i + 1}")));
        Row("\uE7F4", Text.Screen, Text.ScreenHint, Choice(screens, s.Monitor, v => Settings.Update(x => x.Monitor = v)));
        var gap = new Slider { Minimum = 0, Maximum = 40, Value = s.TopGap, Width = 160 };
        gap.ValueChanged += (_, e) => Settings.Update(x => x.TopGap = (int)e.NewValue);
        Row("\uE74A", Text.TopGap, Text.TopGapHint, gap);
        Row("\uE8D6", Text.Equalizer, Text.EqualizerHint, Toggle(s.Equalizer, on => Settings.Update(x => x.Equalizer = on)));

        var version = typeof(App).Assembly.GetName().Version!;
        Panel.Children.Add(new TextBlock { Text = $"Dinamik {version.ToString(3)}", FontSize = 12, Opacity = 0.6, Margin = new Thickness(2, 18, 0, 0) });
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
