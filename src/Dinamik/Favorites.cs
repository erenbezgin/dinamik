using System.Text.Json;
using Windows.Storage.Streams;

namespace Dinamik;

sealed record Favorite(string Title, string Artist, string App, string? Cover);

/// <summary>Songs the user liked, whatever program they were playing in.</summary>
sealed class Favorites
{
    static readonly string ListPath = Path.Combine(Settings.Folder, "favorites.json"), Covers = Path.Combine(Settings.Folder, "Covers");
    readonly List<Favorite> _items = [];

    public IReadOnlyList<Favorite> Items => _items;
    public event Action? Changed;

    public void Load()
    {
        try { if (File.Exists(ListPath)) _items.AddRange(JsonSerializer.Deserialize(File.ReadAllText(ListPath), SettingsJson.Default.ListFavorite) ?? []); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { Log.Write(e); }
    }

    public Favorite? Find(string title, string artist) => _items.Find(f => f.Title == title && f.Artist == artist);

    public async Task AddAsync(string title, string artist, string app, IRandomAccessStream? cover)
    {
        string? path = null;
        if (cover is not null)
            try
            {
                Directory.CreateDirectory(Covers);
                path = Path.Combine(Covers, Guid.NewGuid().ToString("N"));
                using var from = cover.CloneStream().AsStreamForRead();
                from.Position = 0;
                await using var to = File.Create(path);
                await from.CopyToAsync(to);
            }
            catch (Exception e) { Log.Write(e); path = null; }
        if (Find(title, artist) is not null) return;
        _items.Insert(0, new(title, artist, app, path));
        Save();
    }

    public void Remove(Favorite item)
    {
        if (!_items.Remove(item)) return;
        try { if (item.Cover is not null && Path.GetDirectoryName(item.Cover) == Covers) File.Delete(item.Cover); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Write(e); }
        Save();
    }

    void Save()
    {
        try
        {
            Directory.CreateDirectory(Settings.Folder);
            File.WriteAllText(ListPath, JsonSerializer.Serialize(_items, SettingsJson.Default.ListFavorite));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Write(e); }
        Changed?.Invoke();
    }

    /// <summary>
    /// Windows offers no way to tell a player what to play, so this looks the song up: in Spotify if it came from
    /// there, otherwise on YouTube.
    /// </summary>
    public static void Open(Favorite item)
    {
        string words = Uri.EscapeDataString($"{item.Artist} {item.Title}".Trim());
        Shell.Open(item.App.Contains("spotify", StringComparison.OrdinalIgnoreCase) ? $"spotify:search:{words}" : $"https://www.youtube.com/results?search_query={words}");
    }
}
