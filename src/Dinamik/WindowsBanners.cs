using Microsoft.Win32;

namespace Dinamik;

/// <summary>
/// Turns off Windows' own notification banners while the island shows them instead. Windows keeps one switch per
/// app, so each app's previous value is saved before it is changed and put back when the feature is turned off,
/// Dinamik exits, or it is uninstalled. Notifications still reach the notification centre.
/// </summary>
static class WindowsBanners
{
    const string AppsKey = @"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings";
    const string OwnKey = @"Software\Dinamik", SavedKey = OwnKey + @"\SavedBanners"; // also used by the installer
    const string Switch = "ShowBanner", Choice = "HideWindowsBanners";
    const string NoValue = "none", NoKey = "new";

    public static bool Wanted
    {
        get { using var key = Registry.CurrentUser.OpenSubKey(OwnKey); return key?.GetValue(Choice) is 1; }
        set
        {
            using (var key = Registry.CurrentUser.CreateSubKey(OwnKey)) key.SetValue(Choice, value ? 1 : 0, RegistryValueKind.DWord);
            Sync();
        }
    }

    /// <summary>Banners are hidden only while the island can really take their place.</summary>
    static bool Active => Wanted && Settings.Current.ShowNotifications && NotificationService.Allowed;

    public static void Sync()
    {
        if (!Active) { Restore(); return; }
        Try(() =>
        {
            using var apps = Registry.CurrentUser.OpenSubKey(AppsKey);
            if (apps is null) return;
            foreach (string app in Apps(apps, "").ToList()) Hide(app);
        });
    }

    /// <summary>Covers an app that sent its first notification after the last sync.</summary>
    public static void HideFor(string? app)
    {
        if (!string.IsNullOrEmpty(app) && Active) Try(() => Hide(app));
    }

    public static void Restore() => Try(() =>
    {
        using var saved = Registry.CurrentUser.OpenSubKey(SavedKey, true);
        if (saved is null) return;
        foreach (string app in saved.GetValueNames())
        {
            string before = saved.GetValue(app) as string ?? NoValue;
            string path = AppsKey + @"\" + app;
            bool empty = false;
            using (var key = Registry.CurrentUser.OpenSubKey(path, true))
            {
                // Anything but our own 0 means somebody chose a value since; that choice stays.
                if (key?.GetValue(Switch) is 0)
                {
                    if (int.TryParse(before, out int value)) key.SetValue(Switch, value, RegistryValueKind.DWord);
                    else key.DeleteValue(Switch, false);
                }
                empty = key is { ValueCount: 0, SubKeyCount: 0 };
            }
            if (before == NoKey && empty) Registry.CurrentUser.DeleteSubKey(path, false);
            saved.DeleteValue(app, false);
        }
    });

    static void Hide(string app)
    {
        string path = AppsKey + @"\" + app;
        using var existing = Registry.CurrentUser.OpenSubKey(path);
        object? before = existing?.GetValue(Switch);
        if (before is 0) return; // already off, by us or by the user
        // Saved first, so a crash in between can never lose the old value.
        using (var saved = Registry.CurrentUser.CreateSubKey(SavedKey))
            saved.SetValue(app, before is int value ? value.ToString() : existing is null ? NoKey : NoValue);
        using var key = Registry.CurrentUser.CreateSubKey(path);
        key.SetValue(Switch, 0, RegistryValueKind.DWord);
    }

    /// <summary>App ids may contain backslashes, which the registry stores as nested keys.</summary>
    static IEnumerable<string> Apps(RegistryKey key, string prefix)
    {
        foreach (string name in key.GetSubKeyNames())
        {
            using var child = key.OpenSubKey(name);
            if (child is null) continue;
            if (child.SubKeyCount == 0 || child.ValueCount > 0) yield return prefix + name;
            foreach (string nested in Apps(child, prefix + name + @"\")) yield return nested;
        }
    }

    static void Try(Action action)
    {
        try { action(); }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException or System.Security.SecurityException) { Log.Write(e); }
    }
}
