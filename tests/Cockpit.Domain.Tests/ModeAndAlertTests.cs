using Cockpit.Domain.Metrics;
using Cockpit.Domain.Rules;

namespace Cockpit.Domain.Tests;

public class ModeDeciderTests
{
    private static TimeSpan S(double s) => TimeSpan.FromSeconds(s);

    [Fact]
    public void Idle_After10sBelow10Pct()
    {
        var m = new ModeDecider();
        Assert.Equal(AppMode.Work, m.Decide(S(0), false, 5, 5));
        Assert.Equal(AppMode.Work, m.Decide(S(9), false, 5, 5));
        Assert.Equal(AppMode.Idle, m.Decide(S(10), false, 5, 5));
    }

    [Fact]
    public void LoadSpike_ResetsIdleTimer()
    {
        var m = new ModeDecider();
        m.Decide(S(0), false, 5, 5);
        m.Decide(S(8), false, 40, 5);
        Assert.Equal(AppMode.Work, m.Decide(S(12), false, 5, 5));
    }

    [Fact]
    public void UnknownLoad_IsNotIdle()
    {
        var m = new ModeDecider();
        m.Decide(S(0), false, null, 5);
        Assert.Equal(AppMode.Work, m.Decide(S(20), false, null, 5));
    }

    [Fact]
    public void Game_WinsOverIdle() => Assert.Equal(AppMode.Gaming, new ModeDecider().Decide(S(0), true, 1, 1));
}

public class ThrottleDetectorTests
{
    private static TimeSpan T(double s) => TimeSpan.FromSeconds(s);

    [Fact]
    public void Throttle_ClockDropUnderHeatAndLoad()
    {
        var d = new ThrottleDetector();
        d.Update(T(0), 2589, 99, MetricState.Ok);
        Assert.False(d.Update(T(1), 2105, 99, MetricState.Hot));
        Assert.True(d.Update(T(2), 2105, 99, MetricState.Hot));
        Assert.Equal(2589, d.RecentMaxClock);
    }

    [Fact]
    public void Throttle_NotWhenLoadLow()
    {
        var d = new ThrottleDetector();
        d.Update(T(0), 2589, 99, MetricState.Ok);
        d.Update(T(1), 2105, 50, MetricState.Hot);
        Assert.False(d.Update(T(2), 2105, 50, MetricState.Hot));
    }

    [Fact]
    public void Throttle_NotWhenCool()
    {
        var d = new ThrottleDetector();
        d.Update(T(0), 2589, 99, MetricState.Ok);
        d.Update(T(1), 2105, 99, MetricState.Ok);
        Assert.False(d.Update(T(2), 2105, 99, MetricState.Ok));
    }

    [Fact]
    public void Throttle_SmallDrop_Ignored()
    {
        var d = new ThrottleDetector();
        d.Update(T(0), 2589, 99, MetricState.Ok);
        d.Update(T(1), 2400, 99, MetricState.Hot);   // -7%
        Assert.False(d.Update(T(2), 2400, 99, MetricState.Hot));
    }

    [Fact]
    public void Throttle_MaxForgottenAfter30s()
    {
        var d = new ThrottleDetector();
        d.Update(T(0), 2589, 99, MetricState.Ok);
        d.Update(T(31), 2105, 99, MetricState.Hot);
        Assert.False(d.Update(T(32), 2105, 99, MetricState.Hot));
    }
}

public class AlertEvaluatorTests
{
    private static HardwareSnapshot Snap(double? gpuTemp = 70, double? hotspot = 85, double? gpuClock = 2500, double? cpuTemp = 60, double? cpuClock = 4500) =>
        HardwareSnapshot.Empty with
        {
            Gpu = HardwareSnapshot.Empty.Gpu with { TempC = gpuTemp, HotspotC = hotspot, ClockMhz = gpuClock },
            Cpu = HardwareSnapshot.Empty.Cpu with { TempC = cpuTemp, ClockMhz = cpuClock },
        };

    private static Dictionary<MetricId, MetricState> States(params (MetricId Id, MetricState S)[] hot) =>
        hot.ToDictionary(h => h.Id, h => h.S);

    private readonly AlertEvaluator _eval = new();

    [Fact]
    public void Alert_ThrottleTextMatchesSpec()
    {
        var a = _eval.Evaluate(States((MetricId.GpuHotspot, MetricState.Hot)), Snap(hotspot: 106, gpuClock: 2105),
            gpuThrottling: true, cpuThrottling: false, gpuMaxClock: 2589, cpuMaxClock: null);
        Assert.Equal("GPU THERMAL THROTTLING", a!.Title);
        Assert.Equal("Clock 2589 → 2105 MHz · Hotspot 106°C", a.Detail);
        Assert.Equal(MetricId.GpuHotspot, a.Source);
    }

    [Fact]
    public void Alert_HotspotCritical()
    {
        var a = _eval.Evaluate(States((MetricId.GpuHotspot, MetricState.Hot)), Snap(hotspot: 106), false, false, null, null);
        Assert.Equal("GPU HOTSPOT CRITICAL", a!.Title);
        Assert.Equal("106°C", a.Detail);
    }

    [Fact]
    public void Alert_HotspotBeatsTemp()
    {
        var a = _eval.Evaluate(States((MetricId.GpuTemp, MetricState.Hot), (MetricId.GpuHotspot, MetricState.Hot)), Snap(gpuTemp: 88, hotspot: 106), false, false, null, null);
        Assert.Equal("GPU HOTSPOT CRITICAL", a!.Title);
    }

    [Fact]
    public void Alert_CpuTemperatureCritical()
    {
        var a = _eval.Evaluate(States((MetricId.CpuTemp, MetricState.Hot)), Snap(cpuTemp: 82.4), false, false, null, null);
        Assert.Equal("CPU TEMPERATURE CRITICAL", a!.Title);
        Assert.Equal("82°C", a.Detail);
    }

    [Fact]
    public void Alert_FpsHot_NoBanner() =>
        Assert.Null(_eval.Evaluate(States((MetricId.Fps, MetricState.Hot), (MetricId.Ram, MetricState.Hot)), Snap(), false, false, null, null));

    [Fact]
    public void Alert_WarnOnly_NoBanner() =>
        Assert.Null(_eval.Evaluate(States((MetricId.GpuTemp, MetricState.Warn)), Snap(gpuTemp: 80), false, false, null, null));
}

public class ThrottleLatchTests
{
    private static TimeSpan T(double s) => TimeSpan.FromSeconds(s);

    private static ThrottleDetector Throttling()
    {
        var d = new ThrottleDetector();
        d.Update(T(0), 2589, 99, MetricState.Ok);
        d.Update(T(1), 2105, 99, MetricState.Hot);
        Assert.True(d.Update(T(2), 2105, 99, MetricState.Hot));
        return d;
    }

    [Fact]
    public void Throttle_SingleCleanSample_StaysLatched()
    {
        var d = Throttling();
        Assert.True(d.Update(T(3), 2105, 85, MetricState.Hot));    // load jitter
        Assert.True(d.Update(T(4), 2105, 99, MetricState.Warn));
    }

    [Fact]
    public void Throttle_Sustained_DoesNotClearWhenWindowExpires()
    {
        var d = Throttling();
        for (int s = 3; s <= 60; s++) Assert.True(d.Update(T(s), 2105, 99, MetricState.Hot));
        Assert.Equal(2589, d.RecentMaxClock);
    }

    [Fact]
    public void Throttle_ClearsAfterThreeCleanSamples()
    {
        var d = Throttling();
        Assert.True(d.Update(T(3), 2105, 40, MetricState.Ok));
        Assert.True(d.Update(T(4), 2105, 40, MetricState.Ok));
        Assert.False(d.Update(T(5), 2105, 40, MetricState.Ok));
    }

    [Fact]
    public void Throttle_ClockRecovered_CountsAsClean()
    {
        var d = Throttling();
        d.Update(T(3), 2580, 99, MetricState.Hot);
        d.Update(T(4), 2580, 99, MetricState.Hot);
        Assert.False(d.Update(T(5), 2580, 99, MetricState.Hot));
    }
}
