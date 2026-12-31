using System.Globalization;
using System.Net.Http;
using System.Text.Json;

namespace Dinamik;

sealed record Place(string Name, double Latitude, double Longitude);
sealed record Hour(DateTime Time, double Temperature, int Code, bool Day, int Rain);
sealed record Day(DateOnly Date, double High, double Low, int Code, int Rain);
sealed record Forecast(double Temperature, double FeelsLike, int Humidity, double Wind, int Code, bool Day, IReadOnlyList<Hour> Hours, IReadOnlyList<Day> Days);

/// <summary>
/// The weather in the city the user picked, from Open-Meteo, which needs no key or account. Nothing is asked before a
/// city is picked, and only its rounded position is sent.
/// </summary>
sealed class WeatherService
{
    static readonly TimeSpan Fresh = TimeSpan.FromMinutes(20);
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

    Place? _place;
    DateTime _at;
    bool _loading;

    public Forecast? Now { get; private set; }
    public bool Failed { get; private set; }
    public event Action? Changed;

    public static bool Metric => RegionInfo.CurrentRegion.IsMetric;

    static string Number(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

    public async Task UpdateAsync()
    {
        var place = Settings.Current.WeatherPlace;
        if (place != _place) (_place, Now, Failed, _at) = (place, null, false, default);
        if (place is null || _loading || DateTime.UtcNow - _at < Fresh) return;
        _loading = true;
        try
        {
            string units = Metric ? "" : "&temperature_unit=fahrenheit&wind_speed_unit=mph";
            using var json = await GetAsync($"https://api.open-meteo.com/v1/forecast?latitude={Number(place.Latitude)}&longitude={Number(place.Longitude)}"
                + "&current=temperature_2m,apparent_temperature,relative_humidity_2m,wind_speed_10m,weather_code,is_day"
                + "&hourly=temperature_2m,weather_code,is_day,precipitation_probability&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max"
                + "&timezone=auto&forecast_days=6&forecast_hours=13" + units);
            if (place == Settings.Current.WeatherPlace) (Now, Failed, _at) = (Read(json.RootElement), false, DateTime.UtcNow);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            // Being offline is normal: keep showing the last forecast for a while.
            Failed = Now is null || DateTime.UtcNow - _at > TimeSpan.FromHours(3);
            if (e is not (HttpRequestException or TaskCanceledException)) Log.Write(e);
        }
        finally { _loading = false; }
        Changed?.Invoke();
        if (place != Settings.Current.WeatherPlace) _ = UpdateAsync(); // another city was picked meanwhile
    }

    static async Task<JsonDocument> GetAsync(string address)
    {
        await using var stream = await Http.GetStreamAsync(address);
        return await JsonDocument.ParseAsync(stream);
    }

    static Forecast Read(JsonElement root)
    {
        var now = root.GetProperty("current");
        var hours = root.GetProperty("hourly");
        var days = root.GetProperty("daily");
        return new(now.GetProperty("temperature_2m").GetDouble(), now.GetProperty("apparent_temperature").GetDouble(), (int)now.GetProperty("relative_humidity_2m").GetDouble(),
            now.GetProperty("wind_speed_10m").GetDouble(), now.GetProperty("weather_code").GetInt32(), now.GetProperty("is_day").GetInt32() == 1,
            [.. Enumerable.Range(0, hours.GetProperty("time").GetArrayLength()).Select(i => new Hour(DateTime.Parse(hours.GetProperty("time")[i].GetString()!, CultureInfo.InvariantCulture),
                Value(hours, "temperature_2m", i), (int)Value(hours, "weather_code", i), Value(hours, "is_day", i) == 1, (int)Value(hours, "precipitation_probability", i)))],
            [.. Enumerable.Range(0, days.GetProperty("time").GetArrayLength()).Select(i => new Day(DateOnly.Parse(days.GetProperty("time")[i].GetString()!, CultureInfo.InvariantCulture),
                Value(days, "temperature_2m_max", i), Value(days, "temperature_2m_min", i), (int)Value(days, "weather_code", i), (int)Value(days, "precipitation_probability_max", i)))]);

        static double Value(JsonElement of, string name, int i) => of.GetProperty(name)[i] is { ValueKind: JsonValueKind.Number } v ? v.GetDouble() : 0;
    }

    /// <summary>Cities with that name, the largest first.</summary>
    public static async Task<IReadOnlyList<Place>> FindAsync(string name)
    {
        try
        {
            using var json = await GetAsync($"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(name)}&count=30&language={Text.Culture.TwoLetterISOLanguageName}&format=json");
            if (!json.RootElement.TryGetProperty("results", out var results)) return [];
            // The answer also holds airports, mountains and the like.
            static bool IsTown(JsonElement r) => r.TryGetProperty("feature_code", out var code) && code.GetString()?.StartsWith("PPL") == true;
            static long People(JsonElement r) => r.TryGetProperty("population", out var n) && n.TryGetInt64(out long people) ? people : 0;
            return [.. results.EnumerateArray().Where(IsTown).OrderByDescending(People).Take(6).Select(r => new Place(
                string.Join(", ", new[] { "name", "admin2", "admin1", "country" }.Select(k => r.TryGetProperty(k, out var v) ? v.GetString() : null).Where(v => !string.IsNullOrEmpty(v)).Distinct()),
                r.GetProperty("latitude").GetDouble(), r.GetProperty("longitude").GetDouble()))];
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException) { return []; }
    }

    public static string Icon(int code, bool day) => code switch
    {
        0 => day ? "☀️" : "🌙",
        1 or 2 => day ? "🌤️" : "☁️",
        3 => "☁️",
        45 or 48 => "🌫️",
        >= 51 and <= 57 => "🌦️",
        >= 61 and <= 67 or >= 80 and <= 82 => "🌧️",
        >= 71 and <= 77 or 85 or 86 => "🌨️",
        >= 95 => "⛈️",
        _ => "🌡️",
    };
}
