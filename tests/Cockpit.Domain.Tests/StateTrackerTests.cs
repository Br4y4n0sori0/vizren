using Cockpit.Domain.Rules;

namespace Cockpit.Domain.Tests;

public class StateTrackerTests
{
    [Fact]
    public void Null_IsUnknown() =>
        Assert.Equal(MetricState.Unknown, new StateTracker(ThresholdBand.GpuTemp).Update(null));

    [Fact]
    public void BelowWarn_IsOk() =>
        Assert.Equal(MetricState.Ok, new StateTracker(ThresholdBand.GpuTemp).Update(60));

    [Fact]
    public void Warn_AppliesImmediately() =>
        Assert.Equal(MetricState.Warn, new StateTracker(ThresholdBand.GpuTemp).Update(76));

    [Fact]
    public void Hot_RequiresTwoConsecutiveSamples()
    {
        var t = new StateTracker(ThresholdBand.GpuTemp);
        Assert.NotEqual(MetricState.Hot, t.Update(85));
        Assert.Equal(MetricState.Hot, t.Update(85));
    }

    [Fact]
    public void Hot_SingleSpike_DoesNotTrigger()
    {
        var t = new StateTracker(ThresholdBand.GpuTemp);
        t.Update(85);
        t.Update(70);
        Assert.NotEqual(MetricState.Hot, t.Update(85));
    }

    [Fact]
    public void Hot_ExitsOnlyBelowThresholdMinusMargin()
    {
        var t = new StateTracker(ThresholdBand.GpuTemp);
        t.Update(86);
        t.Update(86);
        Assert.Equal(MetricState.Hot, t.Update(82));   // 84 - 3 = 81 not crossed
        Assert.Equal(MetricState.Warn, t.Update(80));
    }

    [Fact]
    public void Hysteresis_Oscillation_DoesNotFlap()
    {
        var t = new StateTracker(ThresholdBand.GpuTemp);
        t.Update(85);
        t.Update(85);
        var states = new[] { 83.5, 84.5, 83, 84.2, 82.5 }.Select(v => t.Update(v)).ToList();
        Assert.All(states, s => Assert.Equal(MetricState.Hot, s));
    }

    [Fact]
    public void LowerIsWorse_Inverts()
    {
        var t = new StateTracker(new ThresholdBand(90, 60, 5, LowerIsWorse: true), confirmSamples: 1);
        Assert.Equal(MetricState.Hot, t.Update(55));
        Assert.Equal(MetricState.Hot, t.Update(62));   // must rise above 60 + 5
        Assert.Equal(MetricState.Ok, t.Update(120));
    }

    [Fact]
    public void Defaults_MatchSpec()
    {
        Assert.Equal((75, 84, 3), (ThresholdBand.GpuTemp.Warn, ThresholdBand.GpuTemp.Hot, ThresholdBand.GpuTemp.ExitMargin));
        Assert.Equal((95, 105), (ThresholdBand.GpuHotspot.Warn, ThresholdBand.GpuHotspot.Hot));
        Assert.Equal((70, 80), (ThresholdBand.CpuTemp.Warn, ThresholdBand.CpuTemp.Hot));
    }
}
