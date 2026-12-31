using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;

namespace Dinamik;

enum Level { Volume, Brightness }

/// <summary>Reports changes of the volume and the screen's brightness, whoever makes them, and sets the volume.</summary>
sealed class LevelService(DispatcherQueue ui)
{
    Volume? _volume;
    nint _power;
    PowerCallback? _onPower;
    int _brightness = -1;

    /// <summary>What changed, its new value from 0 to 100, and whether sound is muted.</summary>
    public event Action<Level, int, bool>? Changed;

    public void Enable(bool on)
    {
        if (on == _onPower is not null) return;
        if (!on)
        {
            _volume?.Dispose();
            _volume = null;
            if (_power != 0) PowerSettingUnregisterNotification(_power);
            (_power, _onPower, _brightness) = (0, null, -1);
            return;
        }
        try { _volume = new Volume((value, muted) => ui.TryEnqueue(() => Changed?.Invoke(Level.Volume, value, muted))); }
        catch (Exception e) { Log.Write(e); } // no sound hardware

        _onPower = (_, _, setting) =>
        {
            const int Data = 20;
            int now = setting == 0 ? -1 : Marshal.ReadInt32(setting + Data);
            ui.TryEnqueue(() =>
            {
                int before = _brightness;
                _brightness = now;
                // The first report is only the current state, and adaptive brightness creeps in single steps.
                if (before >= 0 && Math.Abs(now - before) > 1) Changed?.Invoke(Level.Brightness, now, false);
            });
            return 0;
        };
        const int DeviceNotifyCallback = 2;
        var subscription = new Subscription(Marshal.GetFunctionPointerForDelegate(_onPower), 0);
        PowerSettingRegisterNotification(new("ADED5E82-B909-4619-9949-F5D71DAC0BCB"), DeviceNotifyCallback, subscription, out _power);
    }

    delegate int PowerCallback(nint context, int type, nint setting);
    readonly record struct Subscription(nint Callback, nint Context);
    [DllImport("powrprof")] static extern int PowerSettingRegisterNotification(in Guid setting, int flags, in Subscription subscription, out nint handle);
    [DllImport("powrprof")] static extern int PowerSettingUnregisterNotification(nint handle);
}

/// <summary>The volume of the current output, following along when another one is chosen.</summary>
sealed class Volume : IDisposable
{
    readonly IMMDeviceEnumerator _devices = (IMMDeviceEnumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(new("BCDE0395-E52F-467C-8E3D-C4579291692E"))!)!;
    readonly Listener _listener;
    readonly Action<int, bool> _changed;
    readonly Lock _lock = new();
    IAudioEndpointVolume? _endpoint;
    (int, bool) _last;

    public Volume(Action<int, bool> changed)
    {
        _changed = changed;
        _listener = new(this);
        _devices.RegisterEndpointNotificationCallback(_listener);
        Follow();
    }

    public int Value
    {
        get { lock (_lock) { if (_endpoint is null) return 0; _endpoint.GetMasterVolumeLevelScalar(out float v); return Percent(v); } }
        set { lock (_lock) _endpoint?.SetMasterVolumeLevelScalar(Math.Clamp(value, 0, 100) / 100f, 0); }
    }

    public bool Muted
    {
        get { lock (_lock) { if (_endpoint is null) return true; _endpoint.GetMute(out bool m); return m; } }
        set { lock (_lock) _endpoint?.SetMute(value, 0); }
    }

    static int Percent(float v) => (int)Math.Round(v * 100);

    void Follow()
    {
        lock (_lock)
        {
            _endpoint?.UnregisterControlChangeNotify(_listener);
            _endpoint = null;
            if (_devices.GetDefaultAudioEndpoint(0, 1, out var device) != 0) return;
            device.Activate(new("5CDF2C82-841E-4546-9722-0CF74078229A"), 23, 0, out object found);
            _endpoint = (IAudioEndpointVolume)found;
            _last = (Value, Muted);
            _endpoint.RegisterControlChangeNotify(_listener);
        }
    }

    public void Dispose()
    {
        lock (_lock) _endpoint?.UnregisterControlChangeNotify(_listener);
        _devices.UnregisterEndpointNotificationCallback(_listener);
    }

    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    sealed class Listener(Volume owner) : IAudioEndpointVolumeCallback, IMMNotificationClient
    {
        public int OnNotify(nint data)
        {
            var now = (Percent(Marshal.PtrToStructure<float>(data + 20)), Marshal.ReadInt32(data + 16) != 0);
            if (now == owner._last) return 0;
            owner._last = now;
            owner._changed(now.Item1, now.Item2);
            return 0;
        }

        public int OnDefaultDeviceChanged(int flow, int role, nint id)
        {
            // Not inside the callback: the audio service waits for it.
            if (flow == 0 && role == 1) Task.Run(() => { try { owner.Follow(); } catch (Exception e) { Log.Write(e); } });
            return 0;
        }

        public int OnDeviceStateChanged(nint id, int state) => 0;
        public int OnDeviceAdded(nint id) => 0;
        public int OnDeviceRemoved(nint id) => 0;
        public int OnPropertyValueChanged(nint id, PropertyKey key) => 0;
    }

    [StructLayout(LayoutKind.Sequential, Size = 20)] struct PropertyKey;

    [ComImport, Guid("657804FA-D6AD-4496-8A60-352752AF4F89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComVisible(true)]
    interface IAudioEndpointVolumeCallback { [PreserveSig] int OnNotify(nint data); }

    [ComImport, Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComVisible(true)]
    interface IMMNotificationClient
    {
        [PreserveSig] int OnDeviceStateChanged(nint id, int state);
        [PreserveSig] int OnDeviceAdded(nint id);
        [PreserveSig] int OnDeviceRemoved(nint id);
        [PreserveSig] int OnDefaultDeviceChanged(int flow, int role, nint id);
        [PreserveSig] int OnPropertyValueChanged(nint id, PropertyKey key);
    }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        void EnumAudioEndpoints(int flow, int states, out nint devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
        void GetDevice(nint id, out IMMDevice device);
        void RegisterEndpointNotificationCallback(IMMNotificationClient client);
        void UnregisterEndpointNotificationCallback(IMMNotificationClient client);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice { void Activate(in Guid type, int context, nint parameters, [MarshalAs(UnmanagedType.IUnknown)] out object result); }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        void RegisterControlChangeNotify(IAudioEndpointVolumeCallback client);
        void UnregisterControlChangeNotify(IAudioEndpointVolumeCallback client);
        void GetChannelCount(out int count);
        void SetMasterVolumeLevel(float decibels, nint context);
        void SetMasterVolumeLevelScalar(float level, nint context);
        void GetMasterVolumeLevel(out float decibels);
        void GetMasterVolumeLevelScalar(out float level);
        void SetChannelVolumeLevel(int channel, float decibels, nint context);
        void SetChannelVolumeLevelScalar(int channel, float level, nint context);
        void GetChannelVolumeLevel(int channel, out float decibels);
        void GetChannelVolumeLevelScalar(int channel, out float level);
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, nint context);
        void GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }
}
