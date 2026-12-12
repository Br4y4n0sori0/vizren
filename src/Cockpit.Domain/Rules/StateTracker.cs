namespace Cockpit.Domain.Rules;

/// <summary>
/// Classifies a stream of values against a <see cref="ThresholdBand"/>.
/// Entering "hot" needs <c>confirmSamples</c> consecutive samples; leaving it needs crossing the exit margin.
/// </summary>
public sealed class StateTracker(ThresholdBand band, int confirmSamples = 2)
{
    private bool _hot;
    private int _hotStreak;

    public ThresholdBand Band { get; } = band;

    public MetricState Update(double? value)
    {
        if (value is not double v)
        {
            _hotStreak = 0;
            return MetricState.Unknown;
        }

        if (_hot)
        {
            if (!Band.LeavesHot(v)) return MetricState.Hot;
            _hot = false;
            _hotStreak = 0;
        }
        else if (Band.ReachesHot(v))
        {
            if (++_hotStreak >= confirmSamples)
            {
                _hot = true;
                return MetricState.Hot;
            }
        }
        else
        {
            _hotStreak = 0;
        }

        return Band.ReachesWarn(v) ? MetricState.Warn : MetricState.Ok;
    }
}
