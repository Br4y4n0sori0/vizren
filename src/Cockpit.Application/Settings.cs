using Cockpit.Domain.Rules;

namespace Cockpit.Application;

public sealed record Thresholds(ThresholdBand GpuTemp, ThresholdBand GpuHotspot, ThresholdBand CpuTemp)
{
    public static Thresholds Default { get; } = new(ThresholdBand.GpuTemp, ThresholdBand.GpuHotspot, ThresholdBand.CpuTemp);
}

public sealed record WindowPlacement(double Left, double Top, double Width, double Height);

public sealed record Settings(
    string? MonitorDeviceName,
    bool AlwaysOnTop,
    bool LaunchWithWindows,
    bool AutoDetectGames,
    int RefreshMs,
    Thresholds Thresholds,
    bool FpsAbsolute,
    double FpsWarn,
    double FpsHot,
    WindowPlacement? Placement)
{
    public static Settings Default { get; } = new(
        MonitorDeviceName: null,
        AlwaysOnTop: true,
        LaunchWithWindows: false,
        AutoDetectGames: true,
        RefreshMs: 500,
        Thresholds: Thresholds.Default,
        FpsAbsolute: false,
        FpsWarn: 90,
        FpsHot: 60,
        Placement: null);
}
