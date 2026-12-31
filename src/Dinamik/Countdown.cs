using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;

namespace Dinamik;

/// <summary>A single countdown. It follows the clock rather than counting ticks, so sleep and load do not slow it down.</summary>
sealed class Countdown
{
    readonly DispatcherQueueTimer _timer;
    DateTime _end;
    TimeSpan _left;
    int _shown;

    public TimeSpan Total { get; private set; }
    public bool Active { get; private set; }
    public bool Paused { get; private set; }
    public TimeSpan Left => !Active ? TimeSpan.Zero : Paused ? _left : _end - DateTime.UtcNow is { Ticks: > 0 } left ? left : TimeSpan.Zero;

    /// <summary>Raised once a second while running, and whenever the state changes.</summary>
    public event Action? Changed;
    public event Action? Finished;

    public Countdown(DispatcherQueue ui)
    {
        _timer = ui.CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(200);
        _timer.Tick += (_, _) => Tick();
    }

    public void Start(TimeSpan time)
    {
        (Total, _end, Active, Paused) = (time, DateTime.UtcNow + time, true, false);
        _timer.Start();
        Changed?.Invoke();
    }

    public void Toggle()
    {
        if (!Active) return;
        if (Paused) { _end = DateTime.UtcNow + _left; _timer.Start(); }
        else { _left = Left; _timer.Stop(); }
        Paused = !Paused;
        Changed?.Invoke();
    }

    public void Cancel()
    {
        _timer.Stop();
        Active = Paused = false;
        Changed?.Invoke();
    }

    void Tick()
    {
        if (Left <= TimeSpan.Zero)
        {
            Cancel();
            Finished?.Invoke();
            return;
        }
        int second = Seconds(Left);
        if (second == _shown) return;
        _shown = second;
        Changed?.Invoke();
    }

    static int Seconds(TimeSpan t) => (int)Math.Ceiling(t.TotalSeconds);

    /// <summary>Rounded up, so a fresh 5-minute timer reads 5:00 and the end is at 0:00.</summary>
    public static string Format(TimeSpan t)
    {
        t = TimeSpan.FromSeconds(Seconds(t));
        return t.ToString(t.TotalHours >= 1 ? @"h\:mm\:ss" : @"m\:ss");
    }

    public static void PlayAlarm()
    {
        const uint Async = 1, NoDefault = 2, FileName = 0x20000;
        PlaySoundW(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media", "Alarm01.wav"), 0, Async | NoDefault | FileName);
    }

    public static void StopAlarm() => PlaySoundW(null, 0, 0);

    [DllImport("winmm", CharSet = CharSet.Unicode)] static extern bool PlaySoundW(string? name, nint module, uint flags);
}
