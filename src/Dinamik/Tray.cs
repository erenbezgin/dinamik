using System.Text;
using System.Text.Json;
using Windows.Storage;

namespace Dinamik;

/// <summary>
/// Files set aside for later. Only their paths are kept, so nothing is duplicated and programs that link to a file
/// keep working after it leaves the tray. Files that would vanish by themselves, such as a picture dragged out of a
/// browser, are copied.
/// </summary>
sealed class Tray
{
    static readonly string ListPath = Path.Combine(Settings.Folder, "tray.json"), Copies = Path.Combine(Settings.Folder, "Tray");
    readonly List<string> _paths = [];

    public IReadOnlyList<string> Paths => _paths;
    public event Action? Changed;

    public void Load()
    {
        try { if (File.Exists(ListPath)) _paths.AddRange(JsonSerializer.Deserialize(File.ReadAllText(ListPath), SettingsJson.Default.ListString) ?? []); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { Log.Write(e); }
    }

    public void Add(IEnumerable<string> paths, IEnumerable<(string Name, Action<Stream> Save)> loose)
    {
        foreach (string path in paths)
            try { Put(IsTemporary(path) && File.Exists(path) ? Keep(Path.GetFileName(path), to => { using var from = File.OpenRead(path); from.CopyTo(to); }) : path); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Write(e); }
        foreach (var (name, save) in loose)
            try { Put(Keep(name, save)); }
            catch (Exception e) { Log.Write(e); }
        Save();
    }

    void Put(string path)
    {
        if (!_paths.Contains(path, StringComparer.OrdinalIgnoreCase)) _paths.Insert(0, path);
    }

    static string Keep(string name, Action<Stream> save)
    {
        Directory.CreateDirectory(Copies);
        // The name comes from another program, so only its last part counts.
        name = string.Concat(Path.GetFileName(name).Split(Path.GetInvalidFileNameChars()));
        if (name.Trim(' ', '.').Length == 0) name = "file";
        string path = Path.Combine(Copies, name);
        for (int n = 2; File.Exists(path); n++) path = Path.Combine(Copies, $"{Path.GetFileNameWithoutExtension(name)} ({n}){Path.GetExtension(name)}");
        try { using var to = File.Create(path); save(to); }
        catch { File.Delete(path); throw; }
        return path;
    }

    static bool IsTemporary(string path) => path.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase);

    public void Remove(string path)
    {
        if (!_paths.Remove(path)) return;
        Forget(path);
        Save();
    }

    public void Clear()
    {
        foreach (string path in _paths) Forget(path);
        _paths.Clear();
        Save();
    }

    /// <summary>Deletes our own copy; a file of the user's is never touched.</summary>
    static void Forget(string path)
    {
        if (!string.Equals(Path.GetDirectoryName(path), Copies, StringComparison.OrdinalIgnoreCase)) return;
        try { File.Delete(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Write(e); }
    }

    void Save()
    {
        try
        {
            Directory.CreateDirectory(Settings.Folder);
            File.WriteAllText(ListPath, JsonSerializer.Serialize(_paths, SettingsJson.Default.ListString));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Write(e); }
        Changed?.Invoke();
    }

    public static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

    public static async Task<List<IStorageItem>> ItemsAsync(IEnumerable<string> paths)
    {
        var items = new List<IStorageItem>();
        foreach (string path in paths.Where(Exists))
            try { items.Add(Directory.Exists(path) ? await StorageFolder.GetFolderFromPathAsync(path) : await StorageFile.GetFileFromPathAsync(path)); }
            catch (Exception e) { Log.Write(e); }
        return items;
    }

    /// <summary>The paths as Explorer would copy them.</summary>
    public static ClipItem ToClip(IReadOnlyList<string> paths)
    {
        const int Header = 20;
        var names = Encoding.Unicode.GetBytes(string.Join('\0', paths) + "\0\0");
        var data = new byte[Header + names.Length];
        data[0] = Header;
        data[16] = 1; // wide characters
        names.CopyTo(data, Header);
        return new(ClipboardHistory.Files, data, string.Join(", ", paths.Select(Path.GetFileName)));
    }
}
