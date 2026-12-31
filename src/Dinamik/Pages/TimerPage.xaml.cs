using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Dinamik.Pages;

public sealed partial class TimerPage : UserControl, IIslandPage
{
    static readonly int[] Choices = [5, 10, 25, 50];
    const int MaxMinutes = 180;

    Countdown? _countdown;
    int _minutes = 25;
    bool _shown;

    public string Id => "Timer";
    public string Title => Dinamik.Text.Timer;
    public string Glyph => "\uE916";
    public bool Available => Settings.Current.Timer || _countdown?.Active == true;
    public (double W, double H) Size => (320, 178);

    public TimerPage()
    {
        InitializeComponent();
        foreach (int m in Choices)
        {
            var chip = new Button { Content = m, Width = 42, Height = 40, Padding = new Thickness(0), CornerRadius = new CornerRadius(20), BorderThickness = new Thickness(0), IsTabStop = false };
            chip.Click += (_, _) => Set(m);
            Presets.Children.Add(chip);
        }
    }

    internal void Attach(Countdown countdown)
    {
        _countdown = countdown;
        _minutes = Math.Clamp(Settings.Current.TimerMinutes, 1, MaxMinutes);
        countdown.Changed += () => { if (_shown) Update(); };
    }

    public void Show(bool shown)
    {
        _shown = shown;
        if (shown) Update();
    }

    void Update()
    {
        if (_countdown is not { } c) return;
        Setup.Visibility = LessButton.Visibility = MoreButton.Visibility = c.Active ? Visibility.Collapsed : Visibility.Visible;
        Running.Visibility = c.Active ? Visibility.Visible : Visibility.Collapsed;
        Time.Text = Countdown.Format(c.Active ? c.Left : TimeSpan.FromMinutes(_minutes));
        Time.Opacity = c.Paused ? 0.5 : 1;
        PauseIcon.Glyph = c.Paused ? "\uF5B0" : "\uF8AE";
        double width = ActualWidth - 44; // the page's side padding
        if (c.Active) Bar.Width = Math.Max(0, width * (c.Left / c.Total));

        AutomationProperties.SetName(LessButton, Dinamik.Text.Less);
        AutomationProperties.SetName(MoreButton, Dinamik.Text.More);
        AutomationProperties.SetName(StartButton, Dinamik.Text.Start);
        AutomationProperties.SetName(CancelButton, Dinamik.Text.Cancel);
        AutomationProperties.SetName(PauseButton, c.Paused ? Dinamik.Text.Resume : Dinamik.Text.Pause);
        for (int i = 0; i < Choices.Length; i++) AutomationProperties.SetName(Presets.Children[i], Dinamik.Text.Minutes(Choices[i]));
    }

    void Set(int minutes)
    {
        _minutes = Math.Clamp(minutes, 1, MaxMinutes);
        Update();
    }

    // Single minutes while short, then steps of five that land on round numbers.
    void OnLess(object s, RoutedEventArgs e) => Set(_minutes <= 10 ? _minutes - 1 : (_minutes - 1) / 5 * 5);
    void OnMore(object s, RoutedEventArgs e) => Set(_minutes < 10 ? _minutes + 1 : (_minutes / 5 + 1) * 5);

    void OnStart(object s, RoutedEventArgs e)
    {
        _countdown?.Start(TimeSpan.FromMinutes(_minutes));
        if (Settings.Current.TimerMinutes != _minutes) Settings.Update(x => x.TimerMinutes = _minutes);
    }

    void OnCancel(object s, RoutedEventArgs e) => _countdown?.Cancel();
    void OnPause(object s, RoutedEventArgs e) => _countdown?.Toggle();
}
