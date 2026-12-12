using System.Globalization;

namespace Cockpit.Infrastructure.Fps;

public readonly record struct FrameSample(TimeSpan Timestamp, double FrameTimeMs);

/// <summary>
/// Parses PresentMon console CSV lines. Column positions come from the header line.
/// Supports 2.x names (CPUStartTime ms, FrameTime) and 1.x names (TimeInSeconds, MsBetweenPresents).
/// </summary>
public sealed class PresentMonCsvParser
{
    private int _timeIndex = -1, _frameIndex = -1;
    private bool _timeInSeconds;

    public bool TryParse(string line, out FrameSample sample)
    {
        sample = default;
        if (string.IsNullOrWhiteSpace(line)) return false;
        var cols = line.Split(',');

        if (cols[0] == "Application")
        {
            _frameIndex = IndexOf(cols, "FrameTime", "MsBetweenPresents");
            _timeIndex = IndexOf(cols, "CPUStartTime", "TimeInSeconds");
            _timeInSeconds = _timeIndex >= 0 && cols[_timeIndex] == "TimeInSeconds";
            return false;
        }
        if (_frameIndex < 0 || _timeIndex < 0 || cols.Length <= Math.Max(_frameIndex, _timeIndex)) return false;

        if (!double.TryParse(cols[_frameIndex], NumberStyles.Float, CultureInfo.InvariantCulture, out var frame) || frame <= 0) return false;
        if (!double.TryParse(cols[_timeIndex], NumberStyles.Float, CultureInfo.InvariantCulture, out var time)) return false;

        sample = new FrameSample(_timeInSeconds ? TimeSpan.FromSeconds(time) : TimeSpan.FromMilliseconds(time), frame);
        return true;
    }

    private static int IndexOf(string[] cols, params string[] names)
    {
        foreach (var n in names)
        {
            var i = Array.IndexOf(cols, n);
            if (i >= 0) return i;
        }
        return -1;
    }
}
