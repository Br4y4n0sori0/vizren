using System.Diagnostics;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace Cockpit.Infrastructure.Sensors;

/// <summary>
/// Windows-side stats. Uses non-localized APIs where possible (GetPerformanceInfo, NetworkInterface, WMI),
/// because performance-counter names are translated on non-English Windows. Any failure yields null.
/// </summary>
public sealed class WindowsStats : IDisposable
{
    private readonly Lazy<int?> _ramSpeed = new(ReadRamSpeed);
    private readonly PerformanceCounter? _diskSecPerTransfer = TryCounter("PhysicalDisk", "Avg. Disk sec/Transfer", "_Total");

    public WindowsStatsReading Read()
    {
        var (committed, limit, cached) = ReadPerformanceInfo();
        double? responseMs = null;
        try { if (_diskSecPerTransfer is not null) responseMs = _diskSecPerTransfer.NextValue() * 1000; } catch { }
        return new WindowsStatsReading(committed, limit, cached, _ramSpeed.Value, responseMs, ReadActiveAdapters());
    }

    internal static IReadOnlyList<ActiveAdapter> ReadActiveAdapters()
    {
        try
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up
                            && n.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211 or NetworkInterfaceType.GigabitEthernet
                            && !IsVirtual(n.Description))
                .Select(n => new ActiveAdapter(n.Name, n.Speed > 0 ? n.Speed / 1e9 : null))
                .ToList();
        }
        catch { return []; }
    }

    private static bool IsVirtual(string description) =>
        new[] { "Virtual", "Hyper-V", "VPN", "TAP", "Loopback", "Bluetooth", "WAN Miniport", "Kernel Debug" }
            .Any(k => description.Contains(k, StringComparison.OrdinalIgnoreCase));

    private static (double?, double?, double?) ReadPerformanceInfo()
    {
        var info = new PerformanceInformation { cb = (uint)Marshal.SizeOf<PerformanceInformation>() };
        if (!GetPerformanceInfo(out info, info.cb)) return (null, null, null);
        double page = (double)info.PageSize;
        double Gb(nuint pages) => pages * page / (1024.0 * 1024 * 1024);
        return (Gb(info.CommitTotal), Gb(info.CommitLimit), Gb(info.SystemCache));
    }

    private static int? ReadRamSpeed()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT ConfiguredClockSpeed FROM Win32_PhysicalMemory");
            var speeds = searcher.Get().Cast<ManagementObject>()
                .Select(m => m["ConfiguredClockSpeed"] is uint u ? (int)u : 0).Where(v => v > 0).ToList();
            return speeds.Count > 0 ? speeds.Min() : null;
        }
        catch { return null; }
    }

    private static PerformanceCounter? TryCounter(string category, string counter, string instance)
    {
        try
        {
            var c = new PerformanceCounter(category, counter, instance, readOnly: true);
            c.NextValue();
            return c;
        }
        catch { return null; }
    }

    public void Dispose() => _diskSecPerTransfer?.Dispose();

    [StructLayout(LayoutKind.Sequential)]
    private struct PerformanceInformation
    {
        public uint cb;
        public nuint CommitTotal, CommitLimit, CommitPeak, PhysicalTotal, PhysicalAvailable, SystemCache, KernelTotal, KernelPaged, KernelNonpaged, PageSize;
        public uint HandleCount, ProcessCount, ThreadCount;
    }

    [DllImport("psapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetPerformanceInfo(out PerformanceInformation info, uint size);
}
