namespace Cockpit.Domain.Metrics;

/// <summary>One normalized reading of the machine. Every value is nullable: null means "sensor not available".</summary>
public sealed record HardwareSnapshot(
    CpuReading Cpu,
    GpuReading Gpu,
    MemoryReading Memory,
    IReadOnlyList<FanReading> Fans,
    IReadOnlyList<DiskReading> Disks,
    IReadOnlyList<NetReading> Networks)
{
    public static HardwareSnapshot Empty { get; } = new(
        new CpuReading(null, null, null, null, []),
        new GpuReading(null, null, null, null, null, null, null),
        new MemoryReading(null, null, null, null, null, null),
        [], [], []);
}

public sealed record CpuReading(double? TempC, double? LoadPct, double? PowerW, double? ClockMhz, IReadOnlyList<double?> ThreadLoadPct);

public sealed record GpuReading(double? TempC, double? HotspotC, double? LoadPct, double? PowerW, double? ClockMhz, double? VramUsedGb, double? VramTotalGb);

public sealed record MemoryReading(double? UsedGb, double? TotalGb, double? CommittedGb, double? CommitLimitGb, double? CachedGb, int? SpeedMts);

public sealed record FanReading(string Label, double? Rpm);

public sealed record DiskReading(string Name, double? ReadMBs, double? WriteMBs, double? ActivePct, double? ResponseMs, double? TempC);

public sealed record NetReading(string Name, double? RecvMbps, double? SendMbps, double? LinkGbps);
