using System.Globalization;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Dinamik.Pages;

/// <summary>This month at a glance, with what is coming up beside it.</summary>
public sealed partial class CalendarPage : UserControl, IIslandPage
{
    const int DaySize = 23, RowHeight = 21, MaxEntries = 40;
    static readonly SolidColorBrush Red = new(Windows.UI.Color.FromArgb(255, 255, 69, 58)), Dim = new(Windows.UI.Color.FromArgb(160, 255, 255, 255)), White = new(Microsoft.UI.Colors.White);

    CalendarService? _calendar;
    bool _shown;

    public string Id => "Calendar";
    public string Title => Dinamik.Text.Calendar;
    public string Glyph => "\uE787";
    public bool Available => Settings.Current.Calendar;
    public (double W, double H) Size => (400, 240);

    public event Action? ConnectRequested;

    public CalendarPage() => InitializeComponent();

    internal void Attach(CalendarService calendar)
    {
        _calendar = calendar;
        calendar.Changed += () => { if (_shown) Fill(); };
    }

    public void Show(bool shown)
    {
        if (shown == _shown) return;
        _shown = shown;
        if (!shown) return;
        Fill();
        Scroller.ChangeView(null, 0, null, true);
    }

    void Fill()
    {
        if (_calendar is not { } c) return;
        var now = DateTime.Now;
        FillMonth(now, c.Entries);
        List.Children.Clear();
        var next = c.Upcoming(now).Take(MaxEntries).ToList();
        foreach (var day in next.GroupBy(e => e.Start < now.Date ? now.Date : e.Start.Date))
        {
            List.Children.Add(new TextBlock { Text = Dinamik.Text.Day(day.Key, now), FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Dim, Margin = new Thickness(8, 6, 0, 2) });
            foreach (var e in day) List.Children.Add(Row(e));
        }
        Info.Visibility = next.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        InfoText.Text = c.Status switch
        {
            CalendarService.State.NoLink => Dinamik.Text.CalendarNoLink,
            CalendarService.State.Loading => Dinamik.Text.CalendarLoading,
            CalendarService.State.Failed => Dinamik.Text.CalendarFailed,
            _ => Dinamik.Text.CalendarNothing,
        };
        ConnectButton.Content = Dinamik.Text.CalendarConnect;
        ConnectButton.Visibility = c.Status is CalendarService.State.NoLink or CalendarService.State.Failed ? Visibility.Visible : Visibility.Collapsed;
    }

    static Grid Row(CalendarEntry e)
    {
        var text = new StackPanel { Margin = new Thickness(8, 0, 0, 0) };
        text.Children.Add(new TextBlock { Text = e.Title.Length > 0 ? e.Title : Dinamik.Text.Untitled, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis });
        string when = e.AllDay ? Dinamik.Text.AllDay : $"{Time(e.Start)} – {Time(e.End)}";
        text.Children.Add(new TextBlock { Text = when, FontSize = 11, Foreground = Dim, TextTrimming = TextTrimming.CharacterEllipsis });
        var line = new Border { Width = 3, CornerRadius = new CornerRadius(1.5), Background = Red, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 3, 0, 3) };
        return new Grid { Children = { line, text }, Padding = new Thickness(6, 1, 0, 1) };
    }

    static string Time(DateTime t) => t.ToString("t", CultureInfo.CurrentCulture);

    void FillMonth(DateTime now, IReadOnlyList<CalendarEntry> entries)
    {
        var culture = Dinamik.Text.Culture;
        Month.Text = now.ToString("MMMM yyyy", culture);
        Days.Children.Clear();
        if (Days.ColumnDefinitions.Count == 0)
            for (int i = 0; i < 7; i++)
            {
                Days.ColumnDefinitions.Add(new() { Width = new GridLength(DaySize) });
                Days.RowDefinitions.Add(new() { Height = new GridLength(RowHeight) });
            }
        int week = (int)CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;
        for (int i = 0; i < 7; i++) Put(new TextBlock { Text = culture.DateTimeFormat.GetAbbreviatedDayName((DayOfWeek)((week + i) % 7)), FontSize = 9.5, Foreground = Dim }, 0, i);

        var first = new DateTime(now.Year, now.Month, 1);
        int skip = ((int)first.DayOfWeek - week + 7) % 7;
        for (int day = 1; day <= DateTime.DaysInMonth(now.Year, now.Month); day++)
        {
            var date = first.AddDays(day - 1);
            int cell = skip + day - 1;
            bool today = date == now.Date;
            if (today) Put(new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(10), Background = Red }, 1 + cell / 7, cell % 7);
            Put(new TextBlock { Text = day.ToString(), FontSize = 11, FontWeight = today ? FontWeights.SemiBold : FontWeights.Normal, Foreground = date < now.Date ? Dim : White }, 1 + cell / 7, cell % 7);
            if (!today && entries.Any(e => e.Start < date.AddDays(1) && (e.End > date || e.Start == date)))
                Put(new Border { Width = 3, Height = 3, CornerRadius = new CornerRadius(1.5), Background = Red, Margin = new Thickness(0, 17, 0, 0) }, 1 + cell / 7, cell % 7);
        }

        void Put(FrameworkElement e, int row, int column)
        {
            (e.HorizontalAlignment, e.VerticalAlignment) = (HorizontalAlignment.Center, VerticalAlignment.Center);
            Grid.SetRow(e, row);
            Grid.SetColumn(e, column);
            Days.Children.Add(e);
        }
    }

    void OnConnect(object sender, RoutedEventArgs e) => ConnectRequested?.Invoke();
}
