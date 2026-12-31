using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace Dinamik;

/// <summary>One reading; shares go from 0 to 1, speeds are in bytes per second. No graphics share means it cannot be read.</summary>
sealed record Usage(double Processor, double? Graphics, ulong MemoryUsed, ulong MemoryTotal, double Down, double Up);

/// <summary>How busy the computer is. Measures only while somebody asks.</summary>
sealed class SystemMonitor : IDisposable
{
    ulong _idle, _all;
    long _down, _up, _at;
    nint _query, _graphics;

    public SystemMonitor()
    {
        if (PdhOpenQueryW(null, 0, out _query) == 0 && PdhAddEnglishCounterW(_query, @"\GPU Engine(*)\Utilization Percentage", 0, out _graphics) != 0) _graphics = 0;
        Read(); // rates need an earlier reading to compare with
    }

    public Usage Read()
    {
        GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);
        ulong all = kernel + user; // kernel time includes idle time
        double processor = all > _all ? 1 - (double)(idle - _idle) / (all - _all) : 0;
        (_idle, _all) = (idle, all);

        var memory = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        GlobalMemoryStatusEx(ref memory);

        long down = 0, up = 0, now = Environment.TickCount64;
        foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
        {
            // Only adapters with a way out; virtual ones on top of them would count the same bytes again.
            if (adapter.OperationalStatus != OperationalStatus.Up || adapter.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
            if (adapter.GetIPProperties().GatewayAddresses.Count == 0) continue;
            var total = adapter.GetIPStatistics();
            down += total.BytesReceived;
            up += total.BytesSent;
        }
        double seconds = Math.Max(0.1, (now - _at) / 1000.0);
        bool compare = _at != 0 && down >= _down && up >= _up;
        var usage = new Usage(Math.Clamp(processor, 0, 1), Graphics(), memory.Total - memory.Free, memory.Total, compare ? (down - _down) / seconds : 0, compare ? (up - _up) / seconds : 0);
        (_down, _up, _at) = (down, up, now);
        return usage;
    }

    /// <summary>The busiest part of the busiest graphics chip, which is the number Task Manager shows.</summary>
    double? Graphics()
    {
        const uint Double = 0x200;
        if (_graphics == 0 || PdhCollectQueryData(_query) != 0) return null;
        uint size = 0;
        PdhGetFormattedCounterArrayW(_graphics, Double, ref size, out _, 0);
        if (size == 0) return null;
        nint buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            if (PdhGetFormattedCounterArrayW(_graphics, Double, ref size, out uint count, buffer) != 0) return null;
            var parts = new Dictionary<string, double>();
            for (int i = 0; i < count; i++)
            {
                var item = Marshal.PtrToStructure<CounterItem>(buffer + i * Marshal.SizeOf<CounterItem>());
                string name = Marshal.PtrToStringUni(item.Name) ?? ""; // pid_4_luid_0x0_0x1_phys_0_eng_3_engtype_3D
                int chip = name.IndexOf("luid", StringComparison.Ordinal);
                if (item.Status > 1 || chip < 0) continue;
                parts[name[chip..]] = parts.GetValueOrDefault(name[chip..]) + item.Value;
            }
            return parts.Count == 0 ? null : Math.Clamp(parts.Values.Max() / 100, 0, 1);
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    public void Dispose()
    {
        if (_query != 0) PdhCloseQuery(_query);
        _query = _graphics = 0;
    }

    [StructLayout(LayoutKind.Sequential)] struct MemoryStatus { public uint Length, Load; public ulong Total, Free, a, b, c, d, e; }
    [StructLayout(LayoutKind.Sequential)] readonly struct CounterItem { public readonly nint Name; public readonly uint Status; public readonly double Value; }
    [DllImport("kernel32")] static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);
    [DllImport("kernel32")] static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
    [DllImport("pdh", CharSet = CharSet.Unicode)] static extern int PdhOpenQueryW(string? source, nint data, out nint query);
    [DllImport("pdh", CharSet = CharSet.Unicode)] static extern int PdhAddEnglishCounterW(nint query, string path, nint data, out nint counter);
    [DllImport("pdh")] static extern int PdhCollectQueryData(nint query);
    [DllImport("pdh")] static extern int PdhGetFormattedCounterArrayW(nint counter, uint format, ref uint size, out uint count, nint items);
    [DllImport("pdh")] static extern int PdhCloseQuery(nint query);
}
