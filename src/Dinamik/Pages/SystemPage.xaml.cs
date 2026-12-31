using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace Dinamik.Pages;

/// <summary>Volume, how busy the computer is, and the batteries around it.</summary>
public sealed partial class SystemPage : UserControl, IIslandPage
{
    static readonly SolidColorBrush Dim = new(Windows.UI.Color.FromArgb(160, 255, 255, 255)), Track = new(Windows.UI.Color.FromArgb(56, 255, 255, 255)),
        Calm = new(Windows.UI.Color.FromArgb(255, 48, 209, 88)), Busy = new(Windows.UI.Color.FromArgb(255, 255, 159, 10)), Full = new(Windows.UI.Color.FromArgb(255, 255, 69, 58));
    const double MeterWidth = 166;

    sealed record Meter(TextBlock Name, TextBlock Value, Border Fill);

    readonly PowerService _power;
    readonly DispatcherQueueTimer _timer;
    readonly Meter _processor, _graphics, _memory;
    readonly TextBlock _network = new() { FontSize = 11, Foreground = Dim };
    SystemMonitor? _monitor;
    Volume? _volume;
    bool _shown, _reading, _showing;
    int _ticks;

    public string Id => "System";
    public string Title => Dinamik.Text.System;
    public string Glyph => "\uE9D9";
    public bool Available => Settings.Current.System;
    public (double W, double H) Size => (400, 212);

    internal SystemPage(PowerService power)
    {
        InitializeComponent();
        _power = power;
        (_processor, _graphics, _memory) = (AddMeter(), AddMeter(), AddMeter());
        Meters.Children.Add(_network);
        _timer = DispatcherQueue.CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(1);
        _timer.Tick += (_, _) => Tick();
        power.Changed += () => { if (_shown) FillDevices(); };
    }

    Meter AddMeter()
    {
        Meter m = new(new() { FontSize = 12 }, new() { FontSize = 12, Foreground = Dim, HorizontalAlignment = HorizontalAlignment.Right }, new() { Height = 5, CornerRadius = new(2.5), HorizontalAlignment = HorizontalAlignment.Left });
        Meters.Children.Add(new StackPanel { Spacing = 5, Children = { new Grid { Children = { m.Name, m.Value } }, new Grid { Children = { new Border { Height = 5, CornerRadius = new(2.5), Background = Track }, m.Fill } } } });
        return m;
    }

    static void Set(Meter m, string name, string value, double share)
    {
        (m.Name.Text, m.Value.Text) = (name, value);
        m.Fill.Width = MeterWidth * share;
        m.Fill.Background = share < 0.6 ? Calm : share < 0.85 ? Busy : Full;
    }

    public void Show(bool shown)
    {
        if (shown == _shown) return;
        _shown = shown;
        if (!shown)
        {
            _timer.Stop();
            _monitor?.Dispose();
            _volume?.Dispose();
            (_monitor, _volume) = (null, null);
            return;
        }
        AutomationProperties.SetName(SoundSlider, Dinamik.Text.Volume);
        AutomationProperties.SetName(MuteButton, Dinamik.Text.Mute);
        try { _volume = new Volume((_, _) => DispatcherQueue.TryEnqueue(ShowVolume)); }
        catch (Exception e) { Log.Write(e); }
        Sound.Visibility = _volume is null ? Visibility.Collapsed : Visibility.Visible;
        ShowVolume();
        FillDevices();
        _ = _power.UpdateAsync();
        _ticks = 0;
        _timer.Start();
        Tick();
    }

    async void Tick()
    {
        if (_reading) return;
        _reading = true;
        try
        {
            if (++_ticks % 30 == 0) _ = _power.UpdateAsync();
            FillDevices();
            var usage = await Task.Run(async () =>
            {
                if (_monitor is null) { _monitor = new(); await Task.Delay(300); }
                return _monitor.Read();
            });
            if (!_shown) return;
            var percent = Dinamik.Text.Culture;
            Set(_processor, Dinamik.Text.Processor, usage.Processor.ToString("P0", percent), usage.Processor);
            Set(_graphics, Dinamik.Text.Graphics, usage.Graphics?.ToString("P0", percent) ?? "–", usage.Graphics ?? 0);
            double used = usage.MemoryUsed / 1073741824.0, total = usage.MemoryTotal / 1073741824.0;
            Set(_memory, Dinamik.Text.Memory, $"{used.ToString("0.0", percent)} / {Math.Round(total)} GB", usage.MemoryUsed / (double)usage.MemoryTotal);
            _network.Text = $"↓ {Dinamik.Text.Bytes((long)usage.Down)}/{Dinamik.Text.Second}   ↑ {Dinamik.Text.Bytes((long)usage.Up)}/{Dinamik.Text.Second}";
        }
        catch (ObjectDisposedException) { }
        catch (Exception e) { Log.Write(e); }
        finally
        {
            _reading = false;
            if (!_shown) { _monitor?.Dispose(); _monitor = null; } // closed while a reading was under way
        }
    }

    void FillDevices()
    {
        Devices.Children.Clear();
        if (_power.Percent is { } own)
        {
            string note = _power.Plugged ? own == 100 ? Dinamik.Text.Charged : Dinamik.Text.PluggedIn : _power.Left is { } left ? Dinamik.Text.TimeLeft(left) : "";
            AddDevice(_power.Plugged ? "\uE83E" : "\uE83F", Dinamik.Text.Battery, note, own);
        }
        foreach (var gadget in _power.Gadgets) AddDevice("\uE702", gadget.Name, gadget.Battery is null ? Dinamik.Text.Connected : "", gadget.Battery);
    }

    void AddDevice(string glyph, string name, string note, int? percent)
    {
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { new TextBlock { Text = name, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis } } };
        if (note.Length > 0) text.Children.Add(new TextBlock { Text = note, FontSize = 11, Foreground = Dim });
        var row = new Grid { ColumnSpacing = 10, MinHeight = 32, Padding = new(8, 0, 4, 0), Children = { new FontIcon { Glyph = glyph, FontSize = 15 }, text } };
        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new());
        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        Grid.SetColumn(text, 1);
        if (percent is { } p)
        {
            var value = new TextBlock { Text = (p / 100.0).ToString("P0", Dinamik.Text.Culture), FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Foreground = p <= 20 ? Full : p <= 40 ? Busy : Calm };
            Grid.SetColumn(value, 2);
            row.Children.Add(value);
        }
        Devices.Children.Add(row);
    }

    // ---- Volume -----------------------------------------------------------------------------------------

    void ShowVolume()
    {
        if (_volume is null) return;
        _showing = true;
        (int value, bool muted) = (_volume.Value, _volume.Muted);
        SoundSlider.Value = value;
        SoundSlider.Opacity = muted ? 0.5 : 1;
        SoundIcon.Glyph = muted || value == 0 ? "\uE74F" : "\uE995";
        _showing = false;
    }

    void OnVolume(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (!_showing && _volume is not null) _volume.Value = (int)e.NewValue;
    }

    void OnWheel(object sender, PointerRoutedEventArgs e)
    {
        SoundSlider.Value += Math.Sign(e.GetCurrentPoint(SoundSlider).Properties.MouseWheelDelta) * 2;
        e.Handled = true;
    }

    void OnMute(object sender, RoutedEventArgs e)
    {
        if (_volume is not null) _volume.Muted = !_volume.Muted;
        ShowVolume();
    }
}
