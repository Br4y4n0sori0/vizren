using Cockpit.Domain.History;
using Cockpit.Domain.Metrics;

namespace Cockpit.Domain.Tests;

public class HistoryTests
{
    [Fact]
    public void RingBuffer_KeepsOrderOldestFirst()
    {
        var b = new RingBuffer<int>(3);
        b.Push(1); b.Push(2);
        Assert.Equal(new[] { 1, 2 }, b.Snapshot());
        Assert.Equal(2, b.Count);
    }

    [Fact]
    public void RingBuffer_DropsOldest()
    {
        var b = new RingBuffer<int>(3);
        foreach (var i in new[] { 1, 2, 3, 4 }) b.Push(i);
        Assert.Equal(new[] { 2, 3, 4 }, b.Snapshot());
    }

    [Fact]
    public void Peak_TracksMaxIgnoringNull()
    {
        var p = new PeakTracker();
        p.Observe(MetricId.GpuTemp, 70);
        p.Observe(MetricId.GpuTemp, null);
        p.Observe(MetricId.GpuTemp, 81);
        p.Observe(MetricId.GpuTemp, 75);
        Assert.Equal(81, p.Peak(MetricId.GpuTemp));
        Assert.Null(p.Peak(MetricId.CpuTemp));
    }

    [Fact]
    public void Peak_Reset_Clears()
    {
        var p = new PeakTracker();
        p.Observe(MetricId.CpuTemp, 66);
        p.Reset();
        Assert.Null(p.Peak(MetricId.CpuTemp));
    }
}
