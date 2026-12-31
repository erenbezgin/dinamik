using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace Dinamik;

enum Sensor { Camera, Microphone }

sealed record SensorUse(Sensor Sensor, string App);

/// <summary>
/// Which programs are using the camera or microphone right now, from the same record that Windows' own privacy page
/// shows. Dinamik itself never opens either of them.
/// </summary>
sealed class SensorService(DispatcherQueue ui)
{
    const string Store = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\";
    const string Desktop = "NonPackaged";

    readonly Dictionary<string, string> _names = [];
    CancellationTokenSource? _stop;

    public IReadOnlyList<SensorUse> InUse { get; private set; } = [];
    public event Action? Changed;
    public event Action<SensorUse>? Started;

    public void Enable(bool on)
    {
        if (on == _stop is not null) return;
        if (!on)
        {
            _stop!.Cancel();
            _stop = null;
            InUse = [];
            Changed?.Invoke();
            return;
        }
        _stop = new();
        var token = _stop.Token;
        new Thread(() => Watch(token)) { IsBackground = true, Name = "Sensors" }.Start();
    }

    /// <summary>Sleeps until Windows changes the record, so it costs nothing while nothing happens.</summary>
    void Watch(CancellationToken stop)
    {
        try
        {
            using var camera = Registry.CurrentUser.OpenSubKey(Store + "webcam");
            using var microphone = Registry.CurrentUser.OpenSubKey(Store + "microphone");
            using var changed = new AutoResetEvent(false);
            bool first = true;
            while (!stop.IsCancellationRequested)
            {
                Listen(camera, changed); // before reading, so nothing slips in between
                Listen(microphone, changed);
                List<SensorUse> now = [.. Read(camera, Sensor.Camera), .. Read(microphone, Sensor.Microphone)];
                bool quiet = first; // what was already on when Dinamik started is not news
                first = false;
                ui.TryEnqueue(() => { if (!stop.IsCancellationRequested) Publish(now, quiet); });
                // A crashed program never signs off, so look again now and then while something is in use.
                int wait = now.Count > 0 ? 5000 : Timeout.Infinite;
                WaitHandle.WaitAny([changed, stop.WaitHandle], wait);
                stop.WaitHandle.WaitOne(250); // programs often switch a device on in several quick steps
            }
        }
        catch (Exception e) { Log.Write(e); }
    }

    void Publish(List<SensorUse> now, bool quiet)
    {
        if (now.SequenceEqual(InUse)) return;
        var before = InUse;
        InUse = now;
        Changed?.Invoke();
        if (!quiet) foreach (var use in now.Except(before)) Started?.Invoke(use);
    }

    IEnumerable<SensorUse> Read(RegistryKey? store, Sensor sensor)
    {
        if (store is null) yield break;
        foreach (string name in store.GetSubKeyNames())
        {
            if (name == Desktop) continue;
            using var app = store.OpenSubKey(name);
            if (On(app)) yield return new(sensor, NameOf(name, PackageName));
        }
        using var desktop = store.OpenSubKey(Desktop);
        foreach (string name in desktop?.GetSubKeyNames() ?? [])
        {
            using var app = desktop!.OpenSubKey(name);
            string path = name.Replace('#', '\\');
            if (On(app) && Running(path)) yield return new(sensor, NameOf(path, ProgramName));
        }

        // Windows writes the stop time when the program lets go; until then it is zero.
        static bool On(RegistryKey? app) => app?.GetValue("LastUsedTimeStop") is long and 0 && app.GetValue("LastUsedTimeStart") is long and not 0;
    }

    static bool Running(string path)
    {
        var found = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path));
        foreach (var p in found) p.Dispose();
        return found.Length > 0;
    }

    string NameOf(string id, Func<string, string> find)
    {
        if (!_names.TryGetValue(id, out var name)) _names[id] = name = find(id);
        return name;
    }

    static string ProgramName(string path)
    {
        try { if (FileVersionInfo.GetVersionInfo(path).FileDescription?.Trim() is { Length: > 0 } text) return text; }
        catch (IOException) { }
        return Path.GetFileNameWithoutExtension(path);
    }

    static string PackageName(string family)
    {
        try
        {
            if (new Windows.Management.Deployment.PackageManager().FindPackagesForUser("", family).FirstOrDefault()?.DisplayName is { Length: > 0 } name) return name;
        }
        catch (Exception e) { Log.Write(e); }
        return family.Split('_')[0];
    }

    static void Listen(RegistryKey? key, AutoResetEvent changed)
    {
        const uint Names = 1, Values = 4, AnyThread = 0x10000000;
        if (key is not null) RegNotifyChangeKeyValue(key.Handle, true, Names | Values | AnyThread, changed.SafeWaitHandle, true);
    }

    [DllImport("advapi32")] static extern int RegNotifyChangeKeyValue(SafeRegistryHandle key, bool subtree, uint filter, SafeWaitHandle changed, bool async);
}
