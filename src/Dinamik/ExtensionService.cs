using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.UI.Dispatching;

namespace Dinamik;

/// <summary>extension.json: what to run and how often.</summary>
sealed class ExtensionManifest
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    /// <summary>A code of Segoe Fluent Icons, such as "EDA2".</summary>
    public string Icon { get; set; } = "";
    public string Command { get; set; } = "";
    public List<string> Arguments { get; set; } = [];
    /// <summary>Seconds between two runs.</summary>
    public int Interval { get; set; } = 60;
}

/// <summary>What an extension prints.</summary>
sealed class ExtensionOutput
{
    public string Title { get; set; } = "";
    public string Text { get; set; } = "";
    /// <summary>From 0 to 1; draws a bar.</summary>
    public double? Progress { get; set; }
    /// <summary>A web address that a click opens.</summary>
    public string? Link { get; set; }
    /// <summary>Shown as a notice each time it changes.</summary>
    public string? Notify { get; set; }
}

[JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true)]
[JsonSerializable(typeof(ExtensionManifest)), JsonSerializable(typeof(ExtensionOutput))]
sealed partial class ExtensionJson : JsonSerializerContext;

sealed class Extension(string folder, ExtensionManifest manifest)
{
    /// <summary>The name of its folder.</summary>
    public string Id { get; } = Path.GetFileName(folder);
    public string Folder => folder;
    public ExtensionManifest Manifest => manifest;
    public string Name => manifest.Name.Length > 0 ? manifest.Name : Id;
    public string Glyph { get; } = int.TryParse(manifest.Icon, System.Globalization.NumberStyles.HexNumber, null, out int code) && code is > 0xE000 and < 0xF900 ? ((char)code).ToString() : "\uEA86";
    public bool Enabled => Settings.Current.Extensions.Contains(Id, StringComparer.OrdinalIgnoreCase);
    public ExtensionOutput? Output { get; set; }
    public string? Error { get; set; }
    public bool Running { get; set; }
    public long Due { get; set; }
}

/// <summary>
/// Extensions are programs of their own that print JSON, so a broken one cannot take the island down with it. They
/// run with the user's rights, which is why each has to be turned on by hand.
/// </summary>
sealed class ExtensionService
{
    const int MaxOutput = 64 * 1024;
    static readonly TimeSpan MaxTime = TimeSpan.FromSeconds(15);
    public static readonly string Folder = Path.Combine(Settings.Folder, "Extensions");

    readonly DispatcherQueueTimer _timer;

    public IReadOnlyList<Extension> Items { get; private set; } = [];
    public IEnumerable<Extension> Active => Items.Where(e => e.Enabled);
    public event Action? Changed;
    public event Action<Extension, string>? Notified;

    public ExtensionService(DispatcherQueue ui)
    {
        _timer = ui.CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(1);
        _timer.Tick += (_, _) => RunDue();
    }

    /// <summary>Looks at the folder again.</summary>
    public void Reload()
    {
        var found = new List<Extension>();
        try
        {
            if (Directory.Exists(Folder))
                foreach (string folder in Directory.GetDirectories(Folder))
                {
                    string file = Path.Combine(folder, "extension.json");
                    if (!File.Exists(file)) continue;
                    try
                    {
                        if (JsonSerializer.Deserialize(File.ReadAllText(file), ExtensionJson.Default.ExtensionManifest) is { Command.Length: > 0 } manifest) found.Add(new(folder, manifest));
                    }
                    catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { Log.Write(e); }
                }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Write(e); }
        Items = found;
        Update();
    }

    /// <summary>Follows what is turned on in the settings.</summary>
    public void Update()
    {
        foreach (var off in Items.Where(e => !e.Enabled)) (off.Output, off.Error, off.Due) = (null, null, 0);
        if (Active.Any()) _timer.Start(); else _timer.Stop();
        Changed?.Invoke();
    }

    void RunDue()
    {
        foreach (var e in Active)
            if (!e.Running && Environment.TickCount64 >= e.Due) _ = RunAsync(e);
    }

    async Task RunAsync(Extension e)
    {
        e.Running = true;
        string? before = e.Output?.Notify;
        bool first = e.Output is null;
        ExtensionOutput? output = null;
        string? error = null;
        try { output = JsonSerializer.Deserialize(await ReadAsync(e), ExtensionJson.Default.ExtensionOutput); }
        catch (OperationCanceledException) { error = Text.ExtensionSlow; }
        catch (JsonException) { error = Text.ExtensionBadOutput; }
        catch (Exception x) { error = x.Message; }
        e.Running = false;
        e.Due = Environment.TickCount64 + Math.Clamp(e.Manifest.Interval, 5, 86400) * 1000L;
        if (!e.Enabled || !Items.Contains(e)) return; // turned off meanwhile
        e.Error = error;
        if (output is not null) e.Output = output;
        Changed?.Invoke();
        if (!first && output?.Notify is { Length: > 0 } notice && notice != before) Notified?.Invoke(e, notice);
    }

    static async Task<string> ReadAsync(Extension e)
    {
        string local = Path.Combine(e.Folder, e.Manifest.Command);
        var start = new ProcessStartInfo(File.Exists(local) ? local : e.Manifest.Command)
        {
            WorkingDirectory = e.Folder, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8,
        };
        foreach (string argument in e.Manifest.Arguments) start.ArgumentList.Add(argument);
        start.Environment["DINAMIK_LANGUAGE"] = Text.Culture.TwoLetterISOLanguageName;
        using var process = await Task.Run(() => Process.Start(start)!);
        using var limit = new CancellationTokenSource(MaxTime);
        try
        {
            var buffer = new char[MaxOutput];
            int length = await process.StandardOutput.ReadBlockAsync(buffer, limit.Token);
            return new(buffer, 0, length);
        }
        finally
        {
            try { if (!process.WaitForExit(200)) process.Kill(true); } catch (Exception x) when (x is InvalidOperationException or System.ComponentModel.Win32Exception or AggregateException) { }
        }
    }
}
