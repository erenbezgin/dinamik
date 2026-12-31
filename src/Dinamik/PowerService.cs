using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Windows.Devices.Enumeration;

namespace Dinamik;

/// <summary>A connected Bluetooth device. Many do not tell their charge.</summary>
sealed record Gadget(string Id, string Name, int? Battery);

/// <summary>The battery of this computer and of what is connected to it by Bluetooth.</summary>
sealed class PowerService(DispatcherQueue ui)
{
    const string Connected = "System.Devices.Aep.IsConnected", Container = "System.Devices.Aep.ContainerId", DeviceContainer = "System.Devices.ContainerId";
    const string Charge = "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2";
    // Windows refuses to search by charge, so this asks for everything Bluetooth.
    const string Parts = "System.Devices.DeviceInstanceId:~<\"BTH\"";
    // Paired devices of both kinds of Bluetooth.
    const string Paired = "(System.Devices.Aep.ProtocolId:=\"{e0cbf06c-cd8b-4647-bb8a-263b43f0f974}\" OR System.Devices.Aep.ProtocolId:=\"{bb7bb05e-5972-42b5-94fc-76eaa7084d49}\") AND System.Devices.Aep.IsPaired:=System.StructuredQueryType.Boolean#True";
    static readonly int[] Warnings = [20, 10, 5];

    readonly Dictionary<string, DeviceInformation> _known = [];
    DeviceWatcher? _watcher;
    bool? _plugged;
    int _percent = 100;
    bool _settled;
    int _round;
    long _started;
    const int Calm = 1000;

    /// <summary>Null without a battery.</summary>
    public int? Percent { get; private set; }
    public bool Plugged => _plugged == true;
    /// <summary>Until empty; unknown while charging and shortly after unplugging.</summary>
    public TimeSpan? Left { get; private set; }
    public IReadOnlyList<Gadget> Gadgets { get; private set; } = [];

    public event Action? Changed;
    public event Action? PluggedChanged;
    public event Action? Low;
    public event Action<Gadget>? GadgetConnected;

    /// <summary>Called every second; asking costs next to nothing.</summary>
    public void Check()
    {
        const byte NoBattery = 128, Unknown = 255;
        if (!GetSystemPowerStatus(out var s) || s.Percent == Unknown || s.Flag == Unknown || (s.Flag & NoBattery) != 0) { Percent = null; return; }
        bool plugged = s.Line == 1;
        bool first = _plugged is null, turned = !first && plugged != _plugged;
        int before = _percent;
        (_plugged, _percent, Percent) = (plugged, s.Percent, s.Percent);
        Left = plugged || s.Seconds < 0 ? null : TimeSpan.FromSeconds(s.Seconds);
        if (turned) PluggedChanged?.Invoke();
        else if (!plugged && !first && Warnings.Any(w => before > w && s.Percent <= w)) Low?.Invoke();
    }

    public void Enable(bool on)
    {
        if (on == _watcher is not null) return;
        if (!on)
        {
            _watcher!.Stop();
            _watcher = null;
            _known.Clear();
            (Gadgets, _settled) = ([], false);
            return;
        }
        var watcher = _watcher = DeviceInformation.CreateWatcher(Paired, [Connected, Container], DeviceInformationKind.AssociationEndpoint);
        watcher.Added += (w, d) => On(w, () => _known[d.Id] = d);
        watcher.Updated += (w, u) => On(w, () => { if (_known.TryGetValue(u.Id, out var d)) d.Update(u); });
        watcher.Removed += (w, u) => On(w, () => _known.Remove(u.Id));
        watcher.EnumerationCompleted += (w, _) => On(w, () => { });
        _started = Environment.TickCount64;
        try { watcher.Start(); }
        catch (Exception e) { Log.Write(e); }
    }

    void On(DeviceWatcher from, Action change) => ui.TryEnqueue(async () =>
    {
        if (from != _watcher) return;
        change();
        // Changes come in bunches, and Windows takes half a minute to say that its first list is complete.
        int mine = ++_round;
        await Task.Delay(Calm);
        if (mine == _round && from == _watcher) await UpdateAsync();
    });

    static bool IsConnected(DeviceInformation d) => d.Properties.TryGetValue(Connected, out var on) && on is true;

    /// <summary>Reads the charge of everything connected; there is no event for it.</summary>
    public async Task UpdateAsync()
    {
        if (_watcher is null) return;
        var connected = _known.Values.Where(IsConnected).ToList();
        var charges = new Dictionary<Guid, int>();
        if (connected.Count > 0)
            try
            {
                foreach (var part in await DeviceInformation.FindAllAsync(Parts, [Charge, DeviceContainer], DeviceInformationKind.Device))
                    if (part.Properties.TryGetValue(DeviceContainer, out var box) && box is Guid id && part.Properties.TryGetValue(Charge, out var charge) && charge is byte percent) charges[id] = percent;
            }
            catch (Exception e) { Log.Write(e); }

        // One device may show up under both kinds of Bluetooth.
        var now = connected.Where(d => d.Name.Length > 0).DistinctBy(d => d.Properties.GetValueOrDefault(Container) ?? d.Id)
            .Select(d => new Gadget(d.Id, d.Name, d.Properties.GetValueOrDefault(Container) is Guid id && charges.TryGetValue(id, out int percent) ? percent : null)).ToList();
        var before = Gadgets;
        Gadgets = now;
        if (!now.SequenceEqual(before)) Changed?.Invoke();
        if (_settled) foreach (var gadget in now.Where(g => before.All(b => b.Name != g.Name))) GadgetConnected?.Invoke(gadget);
        _settled |= Environment.TickCount64 - _started >= Calm; // what was connected before Dinamik started is not news
    }

    struct PowerStatus { public byte Line, Flag, Percent, Saver; public int Seconds, Full; }
    [DllImport("kernel32")] static extern bool GetSystemPowerStatus(out PowerStatus status);
}
