namespace Cockpit.Domain.Rules;

/// <summary>
/// Thermal throttling: clock at least 10% below its rolling 30 s max, under ≥ 90% load,
/// while the device is warm (warn or hot), for 2 consecutive samples.
/// </summary>
public sealed class ThrottleDetector
{
    public const double DropRatio = 0.90;
    public const double MinLoadPct = 90;
    public const int ConfirmSamples = 2;
    public static readonly TimeSpan Window = TimeSpan.FromSeconds(30);

    private readonly Queue<(TimeSpan At, double Clock)> _clocks = new();
    private int _streak;

    public double? RecentMaxClock { get; private set; }

    public bool Update(TimeSpan now, double? clockMhz, double? loadPct, MetricState thermalState)
    {
        while (_clocks.Count > 0 && now - _clocks.Peek().At > Window) _clocks.Dequeue();
        RecentMaxClock = _clocks.Count > 0 ? _clocks.Max(c => c.Clock) : null;

        var warm = thermalState is MetricState.Warn or MetricState.Hot;
        var dropped = clockMhz is double c && RecentMaxClock is double max && c <= max * DropRatio;
        var condition = dropped && loadPct >= MinLoadPct && warm;

        _streak = condition ? _streak + 1 : 0;
        if (clockMhz is double clock) _clocks.Enqueue((now, clock));
        return _streak >= ConfirmSamples;
    }
}
