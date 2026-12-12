using Cockpit.Domain.Rules;

namespace Cockpit.Domain.Tests;

public class FpsStatsTests
{
    private static TimeSpan Ms(double ms) => TimeSpan.FromMilliseconds(ms);

    [Fact]
    public void Empty_IsNull() => Assert.Null(new FpsStats(TimeSpan.FromSeconds(30)).Current(TimeSpan.Zero));

    [Fact]
    public void Average_FromSteadyFrames()
    {
        var s = new FpsStats(TimeSpan.FromSeconds(30));
        var t = TimeSpan.Zero;
        for (int i = 0; i < 600; i++) { t += Ms(1000.0 / 120); s.AddFrame(t, 1000.0 / 120); }
        Assert.Equal(120, s.Current(t)!.Average, 0);
    }

    [Fact]
    public void OnePercentLow_IsAverageOfSlowest1Percent()
    {
        var s = new FpsStats(TimeSpan.FromSeconds(30));
        var t = TimeSpan.Zero;
        for (int i = 0; i < 990; i++) { t += Ms(10); s.AddFrame(t, 10); }
        for (int i = 0; i < 10; i++) { t += Ms(40); s.AddFrame(t, 40); }
        Assert.Equal(25, s.Current(t)!.OnePercentLow, 1);   // 1000 / 40
    }

    [Fact]
    public void OldFrames_LeaveWindow()
    {
        var s = new FpsStats(TimeSpan.FromSeconds(30));
        var t = TimeSpan.Zero;
        for (int i = 0; i < 100; i++) { t += Ms(50); s.AddFrame(t, 50); }          // 20 fps, first 5 s
        for (int i = 0; i < 3000; i++) { t += Ms(10); s.AddFrame(t, 10); }         // 100 fps, next 30 s
        Assert.Equal(100, s.Current(t)!.Average, 0);
    }

    [Fact]
    public void NoFramesRecently_IsNull()
    {
        var s = new FpsStats(TimeSpan.FromSeconds(30));
        s.AddFrame(Ms(10), 10);
        Assert.Null(s.Current(TimeSpan.FromSeconds(31)));
    }

    [Fact]
    public void Relative_StableCappedFps_IsOk() =>
        Assert.Equal(MetricState.Ok, FpsStats.Classify(new FpsReading(59.8, 57.0)));

    [Fact]
    public void Relative_ModerateStutter_IsWarn() =>
        Assert.Equal(MetricState.Warn, FpsStats.Classify(new FpsReading(120, 80)));

    [Fact]
    public void Relative_Stutter_IsHot() =>
        Assert.Equal(MetricState.Hot, FpsStats.Classify(new FpsReading(120, 50)));

    [Fact]
    public void Null_IsUnknown() => Assert.Equal(MetricState.Unknown, FpsStats.Classify(null));
}
