namespace Cockpit.Domain.Rules;

public enum MetricState { Unknown, Idle, Ok, Warn, Hot }

/// <summary>Warn/hot limits for one metric. ExitMargin is the hysteresis gap required to leave "hot".</summary>
public sealed record ThresholdBand(double Warn, double Hot, double ExitMargin, bool LowerIsWorse = false)
{
    public static ThresholdBand GpuTemp { get; } = new(75, 84, 3);
    public static ThresholdBand GpuHotspot { get; } = new(95, 105, 3);
    public static ThresholdBand CpuTemp { get; } = new(70, 80, 3);

    internal bool ReachesHot(double v) => LowerIsWorse ? v <= Hot : v >= Hot;
    internal bool ReachesWarn(double v) => LowerIsWorse ? v <= Warn : v >= Warn;
    internal bool LeavesHot(double v) => LowerIsWorse ? v > Hot + ExitMargin : v < Hot - ExitMargin;
}
