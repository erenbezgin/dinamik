using System.Security.Cryptography;
using System.Text;
using Ical.Net;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using Microsoft.UI.Dispatching;

namespace Dinamik;

sealed record CalendarEntry(string Title, string Place, DateTime Start, DateTime End, bool AllDay);

/// <summary>
/// Upcoming events from an iCalendar link, the private address that Google, Outlook and iCloud offer for a calendar.
/// Windows no longer has a calendar store that programs outside the Store can read. This is Dinamik's only network use,
/// and only happens once a link has been added.
/// </summary>
sealed class CalendarService
{
    public enum State { NoLink, Loading, Ready, Failed }

    const int MaxBytes = 32 << 20;
    static readonly TimeSpan RefreshTime = TimeSpan.FromMinutes(15), Ahead = TimeSpan.FromDays(45), Notice = TimeSpan.FromMinutes(10);
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30), MaxResponseContentBufferSize = MaxBytes };

    readonly DispatcherQueueTimer _timer;
    readonly HashSet<(string, DateTime)> _reminded = [];
    string _link = "";
    int _load;

    public State Status { get; private set; }
    /// <summary>From the start of this month, ordered by start.</summary>
    public IReadOnlyList<CalendarEntry> Entries { get; private set; } = [];
    public event Action? Changed;
    /// <summary>An event is about to start.</summary>
    public event Action<CalendarEntry>? Due;

    public CalendarService(DispatcherQueue ui)
    {
        _timer = ui.CreateTimer();
        _timer.Interval = RefreshTime;
        _timer.Tick += (_, _) => _ = LoadAsync();
    }

    /// <summary>The link lets anyone who has it read the calendar, so Windows encrypts it for this user before it is saved.</summary>
    public static string Link
    {
        get
        {
            if (Settings.Current.CalendarLink is not { Length: > 0 } saved) return "";
            try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(saved), null, DataProtectionScope.CurrentUser)); }
            catch (Exception e) when (e is CryptographicException or FormatException) { Log.Write(e); return ""; }
        }
        set
        {
            string saved = value.Length == 0 ? "" : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser));
            Settings.Update(x => x.CalendarLink = saved);
        }
    }

    /// <summary>Accepts what calendar apps hand out, including webcal:// links. Null when it is not a usable address.</summary>
    public static string? Normalize(string text)
    {
        text = text.Trim();
        if (text.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase)) text = "https://" + text[9..];
        return Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps ? uri.AbsoluteUri : null;
    }

    /// <summary>Follows the settings; call whenever they change.</summary>
    public void Update()
    {
        string link = Settings.Current.Calendar ? Link : "";
        if (link == _link) return;
        _link = link;
        _load++;
        Entries = [];
        if (link.Length == 0)
        {
            _timer.Stop();
            Status = State.NoLink;
            Changed?.Invoke();
            return;
        }
        Status = State.Loading;
        Changed?.Invoke();
        _timer.Start();
        _ = LoadAsync();
    }

    async Task LoadAsync()
    {
        int load = ++_load;
        try
        {
            string text = await Http.GetStringAsync(_link);
            var entries = await Task.Run(() => Read(text, DateTime.Now));
            if (load != _load) return;
            (Entries, Status) = (entries, State.Ready);
        }
        catch (Exception e)
        {
            if (load != _load) return;
            // The message can contain the private link, so only the kind of error is logged.
            Log.Write(new InvalidOperationException($"Calendar could not be loaded: {e.GetType().Name}"));
            if (Entries.Count == 0) Status = State.Failed; // otherwise what was loaded earlier is still useful
        }
        Changed?.Invoke();
        Remind();
    }

    public static List<CalendarEntry> Read(string text, DateTime now)
    {
        if (!text.Contains("BEGIN:VCALENDAR", StringComparison.OrdinalIgnoreCase)) throw new FormatException("Not a calendar.");
        var from = new DateTime(now.Year, now.Month, 1);
        var until = new CalDateTime((now + Ahead).ToUniversalTime(), "UTC");
        var found = new List<CalendarEntry>();
        var since = new CalDateTime(from.AddDays(-1).ToUniversalTime(), "UTC");
        foreach (var calendar in CalendarCollection.Load(text))
        {
            // One malformed event, such as one that ends before it starts, must not hide all the others.
            foreach (var bad in calendar.Events.Where(e => !Valid(e)).ToList()) calendar.Events.Remove(bad);
            foreach (var o in calendar.GetOccurrences<CalendarEvent>(since).TakeWhileBefore(until))
            {
                if (o.Source is not CalendarEvent e || string.Equals(e.Status, "CANCELLED", StringComparison.OrdinalIgnoreCase)) continue;
                var start = Local(o.Period.StartTime);
                var end = o.Period.EffectiveEndTime is { } last ? Local(last) : start;
                if (end <= from && start < from) continue;
                found.Add(new((e.Summary ?? "").Trim(), (e.Location ?? "").Trim(), start, end, !o.Period.StartTime.HasTime));
            }
        }
        return [.. found.OrderBy(e => e.Start).ThenByDescending(e => e.AllDay)];

        bool Valid(CalendarEvent e)
        {
            try { return e.GetOccurrences(since).TakeWhileBefore(until).Count() >= 0; }
            catch (Exception) { return false; }
        }

        // Whole days, and times without a zone, mean the same wherever you are.
        static DateTime Local(CalDateTime t) => t.HasTime && (t.IsUtc || t.TimeZoneName is not null) ? t.AsUtc.ToLocalTime() : t.Value;
    }

    public IEnumerable<CalendarEntry> Upcoming(DateTime now) => Entries.Where(e => e.End > now || e.Start >= now);

    /// <summary>Called every minute.</summary>
    public void Remind()
    {
        var now = DateTime.Now;
        _reminded.RemoveWhere(r => r.Item2 < now);
        foreach (var e in Entries)
            if (!e.AllDay && e.Start > now && e.Start - now <= Notice && _reminded.Add((e.Title, e.Start))) Due?.Invoke(e);
    }
}
