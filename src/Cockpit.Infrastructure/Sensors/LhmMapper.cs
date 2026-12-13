using System.Text.RegularExpressions;
using Cockpit.Domain.Metrics;

namespace Cockpit.Infrastructure.Sensors;

/// <summary>One flattened LibreHardwareMonitor sensor (keeps mapping testable without hardware).</summary>
public sealed record SensorSample(string HardwareType, string HardwareName, string SensorType, string SensorName, float? Value);

public sealed record ActiveAdapter(string Name, double? LinkGbps);

/// <summary>Values LibreHardwareMonitor does not provide, read from Windows.</summary>
public sealed record WindowsStatsReading(
    double? CommittedGb,
    double? CommitLimitGb,
    double? CachedGb,
    int? RamSpeedMts,
    double? DiskResponseMs,
    IReadOnlyList<ActiveAdapter> ActiveAdapters)
{
    public static WindowsStatsReading Empty { get; } = new(null, null, null, null, null, []);
}

/// <summary>
/// Maps LHM sensors to a <see cref="HardwareSnapshot"/>.
/// Rules: non-finite → null; temperatures, clocks and CPU power ≤ 0 → null (driver missing);
/// board fans at 0 RPM → omitted (empty header); GPU fan at 0 RPM → kept (zero-RPM mode).
/// </summary>
public static partial class LhmMapper
{
    private const double BytesPerMB = 1024 * 1024;

    public static HardwareSnapshot Map(IEnumerable<SensorSample> samples, WindowsStatsReading stats)
    {
        var all = samples.Where(s => s.Value is null || float.IsFinite(s.Value.Value)).ToList();
        return new HardwareSnapshot(
            MapCpu(all.Where(s => s.HardwareType == "Cpu").ToList()),
            MapGpu(PickGpu(all)),
            MapMemory(all.Where(s => s.HardwareType == "Memory" && !s.HardwareName.Contains("Virtual")).ToList(), stats),
            MapFans(all),
            MapDisks(all, stats),
            MapNetworks(all, stats));
    }

    private static CpuReading MapCpu(List<SensorSample> cpu)
    {
        var temp = Positive(Find(cpu, "Temperature", "Core (Tctl/Tdie)") ?? Find(cpu, "Temperature", "Tctl") ?? Find(cpu, "Temperature", "CPU Package"));
        var power = Positive(Find(cpu, "Power", "Package"));
        var clock = Positive(Find(cpu, "Clock", "Cores (Average)"))
                    ?? AverageOrNull(cpu.Where(s => s.SensorType == "Clock" && CoreClock().IsMatch(s.SensorName)).Select(s => Positive(V(s))));
        var threads = cpu.Where(s => s.SensorType == "Load" && ThreadLoad().IsMatch(s.SensorName))
            .OrderBy(s => int.Parse(ThreadLoad().Match(s.SensorName).Groups[1].Value))
            .Select(V).ToList();
        return new CpuReading(temp, Find(cpu, "Load", "CPU Total"), power, clock, threads);
    }

    private static List<SensorSample> PickGpu(List<SensorSample> all)
    {
        var gpus = all.Where(s => s.HardwareType.StartsWith("Gpu", StringComparison.Ordinal)).GroupBy(s => s.HardwareName).ToList();
        // Hybrid graphics: the card with the most dedicated memory is the one games run on.
        var best = gpus
            .OrderByDescending(g => Find(g.ToList(), "SmallData", "GPU Memory Total") ?? 0)
            .ThenBy(g => g.First().HardwareType == "GpuIntel" ? 1 : 0)
            .FirstOrDefault();
        return best?.ToList() ?? [];
    }

    private static GpuReading MapGpu(List<SensorSample> gpu)
    {
        double? Mb(string name) => Find(gpu, "SmallData", name) is double mb ? mb / 1024 : null;
        return new GpuReading(
            TempC: Positive(Find(gpu, "Temperature", "GPU Core")),
            HotspotC: Positive(Find(gpu, "Temperature", "GPU Hot Spot")),
            LoadPct: Find(gpu, "Load", "D3D 3D") ?? Find(gpu, "Load", "GPU Core"),
            PowerW: Find(gpu, "Power", "GPU Package") ?? Find(gpu, "Power", "GPU Power"),
            ClockMhz: Positive(Find(gpu, "Clock", "GPU Core")),
            VramUsedGb: Mb("GPU Memory Used"),
            VramTotalGb: Mb("GPU Memory Total"));
    }

    private static MemoryReading MapMemory(List<SensorSample> mem, WindowsStatsReading stats)
    {
        var used = Find(mem, "Data", "Memory Used");
        var available = Find(mem, "Data", "Memory Available");
        return new MemoryReading(used, used + available, stats.CommittedGb, stats.CommitLimitGb, stats.CachedGb, stats.RamSpeedMts);
    }

    private static List<FanReading> MapFans(List<SensorSample> all)
    {
        var fans = new List<FanReading>();
        var board = all.Where(s => s.SensorType == "Fan" && s.HardwareType is "Motherboard" or "SuperIO" && V(s) > 0)
            .OrderBy(s => s.SensorName, StringComparer.Ordinal).ToList();

        // Unknown boards get generic "Fan #N" names. On Nuvoton chips FAN2 is the CPUFAN header by the chip's own pinout.
        var cpu = board.FirstOrDefault(s => s.SensorName.Contains("CPU", StringComparison.OrdinalIgnoreCase))
                  ?? board.FirstOrDefault(s => s.SensorName == "Fan #2" && s.HardwareName.StartsWith("Nuvoton", StringComparison.Ordinal));
        if (cpu is not null) fans.Add(new FanReading("CPU", V(cpu)));

        var gpuFan = PickGpu(all).FirstOrDefault(s => s.SensorType == "Fan");
        if (gpuFan is not null) fans.Add(new FanReading("GPU", V(gpuFan)));

        foreach (var pump in board.Where(s => s.SensorName.Contains("Pump", StringComparison.OrdinalIgnoreCase)))
            fans.Add(new FanReading("PUMP", V(pump)));

        var cases = board.Where(s => s != cpu && !s.SensorName.Contains("CPU", StringComparison.OrdinalIgnoreCase)
                                     && !s.SensorName.Contains("Pump", StringComparison.OrdinalIgnoreCase)).ToList();
        for (int i = 0; i < cases.Count; i++)
            fans.Add(new FanReading(i == 0 ? "CASE" : $"CASE {i + 1}", V(cases[i])));
        return fans;
    }

    private static List<DiskReading> MapDisks(List<SensorSample> all, WindowsStatsReading stats)
    {
        var disks = all.Where(s => s.HardwareType == "Storage").GroupBy(s => s.HardwareName).ToList();
        return disks.Select(g =>
        {
            var d = g.ToList();
            return new DiskReading(
                g.Key.Trim(),   // LHM pads some model names with a trailing space
                Find(d, "Throughput", "Read Rate") / BytesPerMB,
                Find(d, "Throughput", "Write Rate") / BytesPerMB,
                Find(d, "Load", "Total Activity"),
                disks.Count == 1 ? stats.DiskResponseMs : null,
                Positive(d.FirstOrDefault(s => s.SensorType == "Temperature") is { } t ? V(t) : null));
        }).ToList();
    }

    private static List<NetReading> MapNetworks(List<SensorSample> all, WindowsStatsReading stats) =>
        stats.ActiveAdapters.Select(a =>
        {
            var n = all.Where(s => s.HardwareType == "Network" && s.HardwareName == a.Name).ToList();
            return new NetReading(a.Name, Find(n, "Throughput", "Download Speed") * 8 / 1e6, Find(n, "Throughput", "Upload Speed") * 8 / 1e6, a.LinkGbps);
        }).ToList();

    private static double? Find(List<SensorSample> list, string type, string name) =>
        list.FirstOrDefault(s => s.SensorType == type && s.SensorName == name) is { } s ? V(s) : null;

    private static double? V(SensorSample s) => s.Value is float f && float.IsFinite(f) ? f : null;

    private static double? Positive(double? v) => v > 0 ? v : null;

    private static double? AverageOrNull(IEnumerable<double?> values)
    {
        var present = values.Where(v => v is not null).Select(v => v!.Value).ToList();
        return present.Count > 0 ? present.Average() : null;
    }

    [GeneratedRegex(@"^CPU Core #(\d+)$")]
    private static partial Regex ThreadLoad();

    [GeneratedRegex(@"^Core #\d+$")]
    private static partial Regex CoreClock();
}
