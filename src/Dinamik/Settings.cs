using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace Dinamik;

sealed class Settings
{
    public bool ShowNotifications { get; set; } = true;
    public bool HideInFullscreen { get; set; } = true;
    public bool Equalizer { get; set; } = true;
    public bool Tray { get; set; } = true;
    public bool Shortcuts { get; set; } = true;
    public List<string> ShortcutPaths { get; set; } = [];
    public bool Clipboard { get; set; } = true;
    public bool Timer { get; set; } = true;
    /// <summary>The length last used.</summary>
    public int TimerMinutes { get; set; } = 25;
    public bool Calendar { get; set; } = true;
    public bool Weather { get; set; } = true;
    /// <summary>The city whose weather is shown; none until the user picks one.</summary>
    public Place? WeatherPlace { get; set; }
    public bool Downloads { get; set; } = true;
    /// <summary>System page, battery and Bluetooth notices.</summary>
    public bool System { get; set; } = true;
    /// <summary>Camera and microphone notice.</summary>
    public bool Sensors { get; set; } = true;
    /// <summary>Volume and brightness indicator.</summary>
    public bool Levels { get; set; } = true;
    /// <summary>Encrypted; see <see cref="CalendarService.Link"/>.</summary>
    public string CalendarLink { get; set; } = "";
    public int TopGap { get; set; } = 8;
    /// <summary>Device name of the chosen screen; empty means the primary one.</summary>
    public string Monitor { get; set; } = "";
    /// <summary>"tr", "en", or empty to follow Windows.</summary>
    public string Language { get; set; } = "";

    public static Settings Current { get; private set; } = new();
    public static event Action? Changed;

    public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Dinamik");
    static readonly string FilePath = Path.Combine(Folder, "settings.json");

    public static void Load()
    {
        try
        {
            if (File.Exists(FilePath))
                Current = JsonSerializer.Deserialize(File.ReadAllText(FilePath), SettingsJson.Default.Settings) ?? new();
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { Log.Write(e); }
        Current.TopGap = Math.Clamp(Current.TopGap, 0, 40);
    }

    public static void Update(Action<Settings> change)
    {
        change(Current);
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(Current, SettingsJson.Default.Settings));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Write(e); }
        Changed?.Invoke();
    }

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static bool StartWithWindows
    {
        get { using var key = Registry.CurrentUser.OpenSubKey(RunKey); return key?.GetValue("Dinamik") is not null; }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) key.SetValue("Dinamik", $"\"{Environment.ProcessPath}\"");
            else key.DeleteValue("Dinamik", false);
        }
    }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(Settings)), JsonSerializable(typeof(List<string>))]
sealed partial class SettingsJson : JsonSerializerContext;

static class Log
{
    static readonly string FilePath = Path.Combine(Path.GetTempPath(), "Dinamik.log");

    public static void Write(Exception e)
    {
        try
        {
            if (new FileInfo(FilePath) is { Exists: true, Length: > 500_000 }) File.Delete(FilePath);
            File.AppendAllText(FilePath, $"{DateTime.Now:s} {e}\n");
        }
        catch (IOException) { }
    }
}
