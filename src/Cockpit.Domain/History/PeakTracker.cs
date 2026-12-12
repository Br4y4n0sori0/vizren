using Cockpit.Domain.Metrics;

namespace Cockpit.Domain.History;

/// <summary>Session maximum per metric.</summary>
public sealed class PeakTracker
{
    private readonly Dictionary<MetricId, double> _peaks = new();

    public void Observe(MetricId id, double? value)
    {
        if (value is not double v) return;
        if (!_peaks.TryGetValue(id, out var current) || v > current) _peaks[id] = v;
    }

    public double? Peak(MetricId id) => _peaks.TryGetValue(id, out var v) ? v : null;

    public void Reset() => _peaks.Clear();
}
