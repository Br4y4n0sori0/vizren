namespace Cockpit.Domain.Rules;

public sealed record FpsReading(double Average, double OnePercentLow);

/// <summary>Rolling frame statistics over a time window (average FPS and 1% low).</summary>
public sealed class FpsStats(TimeSpan window)
{
    public const double WarnRatio = 0.75;
    public const double HotRatio = 0.50;

    private readonly Queue<(TimeSpan At, double FrameMs)> _frames = new();

    public void AddFrame(TimeSpan timestamp, double frameTimeMs)
    {
        if (frameTimeMs > 0) _frames.Enqueue((timestamp, frameTimeMs));
    }

    public FpsReading? Current(TimeSpan now)
    {
        var cutoff = now - window;
        while (_frames.Count > 0 && _frames.Peek().At <= cutoff) _frames.Dequeue();
        if (_frames.Count == 0) return null;

        var times = _frames.Select(f => f.FrameMs).ToArray();
        var average = 1000.0 * times.Length / times.Sum();

        Array.Sort(times);
        var slowestCount = Math.Max(1, times.Length / 100);
        var slowestMean = times.AsSpan(times.Length - slowestCount).ToArray().Average();
        return new FpsReading(average, 1000.0 / slowestMean);
    }

    public void Clear() => _frames.Clear();

    /// <summary>Relative rule: the 1% low compared with the game's own average pace.</summary>
    public static MetricState Classify(FpsReading? reading)
    {
        if (reading is null || reading.Average <= 0) return MetricState.Unknown;
        var ratio = reading.OnePercentLow / reading.Average;
        return ratio < HotRatio ? MetricState.Hot : ratio < WarnRatio ? MetricState.Warn : MetricState.Ok;
    }
}
