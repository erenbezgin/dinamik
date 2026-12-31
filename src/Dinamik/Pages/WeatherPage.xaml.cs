using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Dinamik.Pages;

/// <summary>Now, the next hours and the next days.</summary>
public sealed partial class WeatherPage : UserControl, IIslandPage
{
    static readonly SolidColorBrush Dim = new(Windows.UI.Color.FromArgb(160, 255, 255, 255)), Rain = new(Windows.UI.Color.FromArgb(255, 100, 180, 255));
    static readonly FontFamily Emoji = new("Segoe UI Emoji");
    readonly WeatherService _weather;
    bool _shown;

    public string Id => "Weather";
    public string Title => Dinamik.Text.Weather;
    public string Glyph => "\uE753";
    public bool Available => Settings.Current.Weather;
    public (double W, double H) Size => (400, 264);
    public event Action? ChooseRequested;

    internal WeatherPage(WeatherService weather)
    {
        InitializeComponent();
        _weather = weather;
        weather.Changed += () => { if (_shown) Fill(); };
        for (int i = 0; i < 6; i++) Hours.ColumnDefinitions.Add(new());
        for (int i = 0; i < 5; i++) Days.ColumnDefinitions.Add(new());
    }

    public void Show(bool shown)
    {
        if (shown == _shown) return;
        _shown = shown;
        if (!shown) return;
        _ = _weather.UpdateAsync();
        Fill();
    }

    void OnChoose(object sender, RoutedEventArgs e) => ChooseRequested?.Invoke();

    void Fill()
    {
        var place = Settings.Current.WeatherPlace;
        var now = place is null ? null : _weather.Now;
        Weather.Visibility = now is null ? Visibility.Collapsed : Visibility.Visible;
        Empty.Visibility = now is null ? Visibility.Visible : Visibility.Collapsed;
        ChooseButton.Visibility = place is null ? Visibility.Visible : Visibility.Collapsed;
        ChooseButton.Content = Dinamik.Text.ChooseCity;
        EmptyText.Text = place is null ? Dinamik.Text.WeatherEmpty : _weather.Failed ? Dinamik.Text.WeatherFailed : Dinamik.Text.Loading;
        if (now is null) return;

        var culture = Dinamik.Text.Culture;
        NowIcon.Text = WeatherService.Icon(now.Code, now.Day);
        NowTemperature.Text = Degrees(now.Temperature);
        NowText.Text = $"{place!.Name.Split(',')[0]} · {Dinamik.Text.WeatherName(now.Code)}";
        NowDetails.Text = Dinamik.Text.WeatherDetails(Degrees(now.FeelsLike), (now.Humidity / 100.0).ToString("P0", culture), $"{Math.Round(now.Wind)} {(WeatherService.Metric ? "km/" + (culture.Name == "tr-TR" ? "sa" : "h") : "mph")}");

        Hours.Children.Clear();
        int column = 0;
        foreach (var h in now.Hours.Where((_, i) => i % 2 == 1).Take(6))
            Add(Hours, column++, h.Time.ToString("t", System.Globalization.CultureInfo.CurrentCulture), WeatherService.Icon(h.Code, h.Day), Degrees(h.Temperature), null, h.Rain);
        Days.Children.Clear();
        column = 0;
        foreach (var d in now.Days.Skip(1).Take(5))
            Add(Days, column++, d.Date.ToString("ddd", culture), WeatherService.Icon(d.Code, true), Degrees(d.High), Degrees(d.Low), d.Rain);
    }

    static string Degrees(double v) => $"{Math.Round(v) + 0.0:0}°"; // no "-0"

    static void Add(Grid to, int column, string when, string icon, string first, string? second, int rain)
    {
        var numbers = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, HorizontalAlignment = HorizontalAlignment.Center, Children = { new TextBlock { Text = first, FontSize = 12, FontWeight = FontWeights.SemiBold } } };
        if (second is not null) numbers.Children.Add(new TextBlock { Text = second, FontSize = 12, Foreground = Dim });
        var cell = new StackPanel
        {
            Children =
            {
                new TextBlock { Text = when, FontSize = 11, Foreground = Dim, HorizontalAlignment = HorizontalAlignment.Center },
                new TextBlock { Text = icon, FontSize = 17, FontFamily = Emoji, HorizontalAlignment = HorizontalAlignment.Center, Margin = new(0, 1, 0, 1) },
                numbers,
                new TextBlock { Text = rain >= 10 ? (rain / 100.0).ToString("P0", Dinamik.Text.Culture) : " ", FontSize = 10, Foreground = Rain, HorizontalAlignment = HorizontalAlignment.Center },
            },
        };
        Grid.SetColumn(cell, column);
        to.Children.Add(cell);
    }
}
