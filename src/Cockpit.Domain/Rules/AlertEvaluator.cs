using System.Globalization;
using Cockpit.Domain.Metrics;

namespace Cockpit.Domain.Rules;

public sealed record Alert(string Title, string Detail, MetricId Source);

/// <summary>
/// Picks the single banner to show. Only temperatures and throttling raise a banner;
/// priority: throttling, hotspot, temperature; GPU before CPU.
/// </summary>
public sealed class AlertEvaluator
{
    public Alert? Evaluate(
        IReadOnlyDictionary<MetricId, MetricState> states,
        HardwareSnapshot s,
        bool gpuThrottling,
        bool cpuThrottling,
        double? gpuMaxClock,
        double? cpuMaxClock)
    {
        bool IsHot(MetricId id) => states.TryGetValue(id, out var st) && st == MetricState.Hot;

        if (gpuThrottling)
            return new Alert("GPU THERMAL THROTTLING",
                $"Clock {N(gpuMaxClock)} → {N(s.Gpu.ClockMhz)} MHz · Hotspot {N(s.Gpu.HotspotC ?? s.Gpu.TempC)}°C",
                MetricId.GpuHotspot);
        if (cpuThrottling)
            return new Alert("CPU THERMAL THROTTLING",
                $"Clock {N(cpuMaxClock)} → {N(s.Cpu.ClockMhz)} MHz · Temp {N(s.Cpu.TempC)}°C",
                MetricId.CpuTemp);
        if (IsHot(MetricId.GpuHotspot))
            return new Alert("GPU HOTSPOT CRITICAL", $"{N(s.Gpu.HotspotC)}°C", MetricId.GpuHotspot);
        if (IsHot(MetricId.GpuTemp))
            return new Alert("GPU TEMPERATURE CRITICAL", $"{N(s.Gpu.TempC)}°C", MetricId.GpuTemp);
        if (IsHot(MetricId.CpuTemp))
            return new Alert("CPU TEMPERATURE CRITICAL", $"{N(s.Cpu.TempC)}°C", MetricId.CpuTemp);
        return null;
    }

    private static string N(double? v) => v is double d ? Math.Round(d).ToString(CultureInfo.InvariantCulture) : "--";
}
