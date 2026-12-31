using Microsoft.UI.Dispatching;
using Windows.Storage.Streams;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace Dinamik;

sealed record IslandNotification(string App, string Title, string Body, IRandomAccessStream? Icon, string? AppId)
{
    public string Glyph { get; init; } = "\uEA8F";
    /// <summary>How long it stays, when not the usual time.</summary>
    public TimeSpan? Time { get; init; }
    public Action? Tapped { get; init; }
}

/// <summary>
/// Reads incoming toasts. The official change event needs a packaged app, and listing every notification takes
/// Windows about 0.2 s per item, so this waits for the notification store to change and fetches only what is new.
/// </summary>
sealed class NotificationService(DispatcherQueue ui)
{
    FileSystemWatcher? _watcher;
    Timer? _debounce;
    uint _last;
    int _reading;
    bool _again;
    HashSet<uint>? _listed;

    /// <summary>Raised on the UI thread.</summary>
    public event Action<IslandNotification>? Arrived;

    public void Start()
    {
        if (_watcher is not null) return;
        try
        {
            _last = NotificationIds.Latest() ?? 0;
            _debounce = new Timer(_ => _ = ReadNewAsync());
            _watcher = new FileSystemWatcher(NotificationIds.Folder, "wpndatabase.db*") { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size };
            _watcher.Changed += (_, _) => _debounce?.Change(40, Timeout.Infinite);
            _watcher.EnableRaisingEvents = true;
            if (_last == 0) _ = ReadNewAsync(); // learn what is already there
        }
        catch (Exception e) { Log.Write(e); }
    }

    public void Stop()
    {
        _watcher?.Dispose();
        _debounce?.Dispose();
        (_watcher, _debounce, _listed) = (null, null, null);
    }

    public static bool Allowed
    {
        get
        {
            try { return UserNotificationListener.Current.GetAccessStatus() == UserNotificationListenerAccessStatus.Allowed; }
            catch (Exception e) { Log.Write(e); return false; }
        }
    }

    public static async Task<bool> RequestAsync()
    {
        try { return await UserNotificationListener.Current.RequestAccessAsync() == UserNotificationListenerAccessStatus.Allowed; }
        catch (Exception e) { Log.Write(e); return false; }
    }

    async Task ReadNewAsync()
    {
        if (Interlocked.Exchange(ref _reading, 1) == 1) { _again = true; return; }
        try
        {
            do
            {
                _again = false;
                if (!Allowed) return;
                foreach (var n in await FindNewAsync())
                    if (await ReadAsync(n) is { } item) ui.TryEnqueue(() => Arrived?.Invoke(item));
            } while (_again);
        }
        catch (Exception e) { Log.Write(e); }
        finally { Volatile.Write(ref _reading, 0); }
    }

    async Task<List<UserNotification>> FindNewAsync()
    {
        var listener = UserNotificationListener.Current;
        var found = new List<UserNotification>();
        if (_last > 0 && NotificationIds.NewerThan(_last) is { } ids)
        {
            foreach (uint id in ids)
            {
                _last = id;
                if (listener.GetNotification(id) is { } n) found.Add(n);
            }
            return found;
        }
        var all = await listener.GetNotificationsAsync(NotificationKinds.Toast);
        if (_listed is { } listed) found.AddRange(all.Where(n => !listed.Contains(n.Id)).OrderBy(n => n.CreationTime));
        _listed = all.Select(n => n.Id).ToHashSet();
        return found;
    }

    static async Task<IslandNotification?> ReadAsync(UserNotification n)
    {
        var texts = n.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric)?.GetTextElements()
            .Select(t => t.Text.Trim()).Where(t => t.Length > 0).ToList() ?? [];
        string app = "";
        string? id = null;
        IRandomAccessStream? icon = null;
        try
        {
            app = n.AppInfo.DisplayInfo.DisplayName;
            id = n.AppInfo.AppUserModelId;
            if (n.AppInfo.DisplayInfo.GetLogo(new Windows.Foundation.Size(64, 64)) is { } logo) icon = await logo.OpenReadAsync();
        }
        catch (Exception) { /* Desktop apps often have no logo or app info; the island falls back to a bell. */ }
        if (texts.Count == 0 && app.Length == 0) return null;
        return new(app, texts.Count > 0 ? texts[0] : app, string.Join(" ", texts.Skip(1)).ReplaceLineEndings(" "), icon, id);
    }
}
