using System.Diagnostics;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace Dinamik;

/// <summary>A newer version on GitHub. The digest is what GitHub computed when the file was uploaded.</summary>
sealed record Release(Version Version, string Page, string Setup, string Sha256);

enum UpdateState { Idle, Checking, Current, Found, Downloading, Failed }

/// <summary>Looks for a newer release once a day. Nothing is downloaded or installed before the user says so.</summary>
sealed class Updater(Version current)
{
    const string Latest = "https://api.github.com/repos/erenbezgin/dinamik/releases/latest", Downloads = "https://github.com/erenbezgin/dinamik/releases/download/";
    static readonly TimeSpan Often = TimeSpan.FromHours(24);
    static readonly HttpClient Http = CreateClient();
    DateTime _next = DateTime.UtcNow + TimeSpan.FromMinutes(1); // leave the start of Windows alone

    public UpdateState State { get; private set; }
    public Release? Found { get; private set; }
    /// <summary>From 0 to 1.</summary>
    public double Progress { get; private set; }
    public event Action? Changed;
    public event Action<Release>? Discovered;

    /// <summary>A copy that was not installed cannot be replaced by the installer.</summary>
    public static bool Installed => File.Exists(Path.Combine(AppContext.BaseDirectory, "unins000.exe"));

    static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Dinamik"); // GitHub refuses requests without one
        return client;
    }

    void Set(UpdateState state)
    {
        State = state;
        Changed?.Invoke();
    }

    /// <summary>Called every second.</summary>
    public void Tick()
    {
        if (DateTime.UtcNow >= _next) _ = CheckAsync();
    }

    public async Task CheckAsync()
    {
        if (State is UpdateState.Checking or UpdateState.Downloading) return;
        _next = DateTime.UtcNow + Often;
        Set(UpdateState.Checking);
        try
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            using var json = JsonDocument.Parse(await Http.GetStringAsync(Latest, limit.Token));
            var before = Found;
            Found = Read(json.RootElement);
            Set(Found is null ? UpdateState.Current : UpdateState.Found);
            if (Found is not null && Found != before) Discovered?.Invoke(Found);
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            if (e is not (HttpRequestException or OperationCanceledException)) Log.Write(e);
            Set(UpdateState.Failed);
        }
    }

    Release? Read(JsonElement release)
    {
        if (!Version.TryParse(release.GetProperty("tag_name").GetString()?.TrimStart('v'), out var version) || version <= new Version(current.Major, current.Minor, current.Build)) return null;
        foreach (var asset in release.GetProperty("assets").EnumerateArray())
        {
            string name = asset.GetProperty("name").GetString() ?? "", address = asset.GetProperty("browser_download_url").GetString() ?? "";
            string digest = asset.TryGetProperty("digest", out var d) ? d.GetString() ?? "" : "";
            if (name != $"Dinamik-Setup-{version}.exe" || !address.StartsWith(Downloads, StringComparison.OrdinalIgnoreCase) || !digest.StartsWith("sha256:")) continue;
            return new(version, release.GetProperty("html_url").GetString()!, address, digest[7..]);
        }
        return null;
    }

    /// <summary>Downloads the installer, makes sure it is the published file and starts it, which ends this program.</summary>
    public async Task InstallAsync()
    {
        if (Found is not { } release || State == UpdateState.Downloading) return;
        try
        {
            Progress = 0;
            Set(UpdateState.Downloading);
            using var setup = await DownloadAsync(release);
            if (setup is null) { Set(UpdateState.Failed); return; }
            // The file stays open, so nobody can swap it between the check and the start.
            string tasks = string.Join(',', new[] { Settings.StartWithWindows ? "startup" : null, WindowsBanners.Wanted ? "banners" : null }.Where(t => t is not null));
            Process.Start(new ProcessStartInfo(setup.Name, $"/SILENT /SUPPRESSMSGBOXES /NORESTART /TASKS=\"{tasks}\"") { UseShellExecute = false })?.Dispose();
            await Task.Delay(TimeSpan.FromSeconds(30)); // the installer closes us well before this
            Set(UpdateState.Failed);
        }
        catch (Exception e)
        {
            Log.Write(e);
            Set(UpdateState.Failed);
        }
    }

    /// <summary>The checked file, open for reading, or null if it is not what was published.</summary>
    internal async Task<FileStream?> DownloadAsync(Release release)
    {
        string folder = Path.Combine(Path.GetTempPath(), "Dinamik-Update");
        if (Directory.Exists(folder)) Directory.Delete(folder, true); // an earlier update
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, $"Dinamik-Setup-{release.Version}.exe");
        using (var response = await Http.GetAsync(release.Setup, HttpCompletionOption.ResponseHeadersRead))
        {
            response.EnsureSuccessStatusCode();
            long total = response.Content.Headers.ContentLength ?? 0, done = 0;
            await using var from = await response.Content.ReadAsStreamAsync();
            await using var to = File.Create(path);
            var buffer = new byte[128 * 1024];
            for (int read, shown = 0; (read = await from.ReadAsync(buffer)) > 0;)
            {
                await to.WriteAsync(buffer.AsMemory(0, read));
                done += read;
                if (total <= 0 || (int)(done * 100 / total) == shown) continue;
                shown = (int)(done * 100 / total);
                Progress = shown / 100.0;
                Changed?.Invoke();
            }
        }
        var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (Convert.ToHexString(await SHA256.HashDataAsync(file)).Equals(release.Sha256, StringComparison.OrdinalIgnoreCase)) return file;
        file.Dispose();
        File.Delete(path);
        return null;
    }
}
