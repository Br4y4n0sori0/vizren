using Cockpit.Domain.Metrics;

namespace Cockpit.Application;

/// <summary>Everything the UI renders for one tick. Serialized camelCase; mirrored by ui/src/types.ts.</summary>
public sealed record UiFrame(
    string Mode,
    string? ModeTag,
    bool DriverAvailable,
    IReadOnlyDictionary<string, MetricView> Metrics,
    IReadOnlyList<FanView> Fans,
    IReadOnlyList<double?> Threads,
    IReadOnlyDictionary<string, double?> Peaks,
    AlertView? Alert,
    IReadOnlyDictionary<string, IReadOnlyList<double?>> History,
    PerfDetails Details);

/// <param name="State">"unknown" | "idle" | "ok" | "warn" | "hot"</param>
public sealed record MetricView(double? Value, string State);

public sealed record FanView(string Label, double? Rpm);

public sealed record AlertView(string Title, string Detail);

public sealed record PerfDetails(
    CpuReading Cpu,
    GpuReading Gpu,
    MemoryReading Memory,
    IReadOnlyList<DiskReading> Disks,
    IReadOnlyList<NetReading> Networks);

public static class MetricKeys
{
    public const string GpuTemp = "gpuTemp", GpuHotspot = "gpuHotspot", GpuLoad = "gpuLoad", GpuPower = "gpuPower", GpuClock = "gpuClock";
    public const string CpuTemp = "cpuTemp", CpuLoad = "cpuLoad", CpuPower = "cpuPower", CpuClock = "cpuClock";
    public const string Fps = "fps", FpsLow = "fpsLow", Ram = "ram", Vram = "vram";
}

public static class HistoryKeys
{
    public const string Cpu = "cpu", CpuTemp = "cpuTemp", Gpu = "gpu", GpuTemp = "gpuTemp", Ram = "ram";
    public static string DiskRead(string name) => $"disk:{name}:read";
    public static string DiskWrite(string name) => $"disk:{name}:write";
    public static string NetRecv(string name) => $"net:{name}:recv";
    public static string NetSend(string name) => $"net:{name}:send";
}
