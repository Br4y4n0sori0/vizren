using Cockpit.Application.Ports;
using Cockpit.Domain.Metrics;
using Cockpit.Domain.Rules;

namespace Cockpit.Application.Tests;

public class SamplerTests
{
    private readonly FakeClock _clock = new();
    private readonly FakeSensors _sensors = new();
    private readonly FakeFps _fps = new();
    private readonly FakeDetector _detector = new();
    private readonly FakeDevTools _devTools = new();
    private readonly FakeSink _sink = new();

    private Sampler NewSampler(Settings? s = null) =>
        new(_sensors, _fps, _detector, _devTools, _sink, _clock, s ?? Settings.Default);

    private void TickFor(Sampler s, double seconds, double step = 0.5)
    {
        for (double t = 0; t < seconds; t += step) { s.Tick(); _clock.Advance(step); }
    }

    [Fact]
    public void Tick_PublishesClassifiedFrame()
    {
        var s = NewSampler();
        _sensors.Set(gpuTemp: 86);
        s.Tick(); _clock.Advance(0.5); s.Tick();
        Assert.Equal("hot", _sink.Last.Metrics[MetricKeys.GpuTemp].State);
        Assert.Equal(86, _sink.Last.Metrics[MetricKeys.GpuTemp].Value);
        Assert.Equal("GPU TEMPERATURE CRITICAL", _sink.Last.Alert!.Title);
    }

    [Fact]
    public void Tick_GameCandidate_TracksFpsAndSetsGamingMode()
    {
        var s = NewSampler();
        _sensors.Set();
        _detector.Candidate = new GameCandidate(42, "Cyberpunk2077.exe");
        _fps.Reading = new FpsReading(118, 95);
        s.Tick();
        Assert.Equal(42, _fps.Tracked);
        Assert.Equal("gaming", _sink.Last.Mode);
        Assert.Equal("Cyberpunk2077.exe", _sink.Last.ModeTag);
        Assert.Equal(118, _sink.Last.Metrics[MetricKeys.Fps].Value);
        Assert.Equal(95, _sink.Last.Metrics[MetricKeys.FpsLow].Value);
        Assert.Equal("ok", _sink.Last.Metrics[MetricKeys.Fps].State);
    }

    [Fact]
    public void Detector_PolledEvery2s_NotEveryTick()
    {
        var s = NewSampler();
        _sensors.Set();
        TickFor(s, 4);                 // 8 ticks
        Assert.Equal(2, _detector.Polls);
    }

    [Fact]
    public void Tick_NoCandidateFor10s_StopsTracking()
    {
        var s = NewSampler();
        _sensors.Set();
        _detector.Candidate = new GameCandidate(42, "game.exe");
        s.Tick();
        _detector.Candidate = null;
        TickFor(s, 9.5);
        Assert.Equal(42, _fps.Tracked);
        TickFor(s, 1.5);
        Assert.Null(_fps.Tracked);
        Assert.NotEqual("gaming", _sink.Last.Mode);
    }

    [Fact]
    public void Work_ModeTagListsTopThreeDevTools()
    {
        var s = NewSampler();
        _sensors.Set();
        _devTools.Names = new() { "claude", "node", "dotnet", "git" };
        s.Tick();
        Assert.Equal("work", _sink.Last.Mode);
        Assert.Equal("claude · node · dotnet", _sink.Last.ModeTag);
    }

    [Fact]
    public void Work_NoDevTools_TagIsNoGame()
    {
        var s = NewSampler();
        _sensors.Set();
        s.Tick();
        Assert.Equal("no game", _sink.Last.ModeTag);
    }

    [Fact]
    public void Idle_GaugesReportIdleState()
    {
        var s = NewSampler();
        _sensors.Set(gpuLoad: 2, cpuLoad: 3, gpuTemp: 40, cpuTemp: 41);
        TickFor(s, 11);
        Assert.Equal("idle", _sink.Last.Mode);
        Assert.Equal("idle", _sink.Last.Metrics[MetricKeys.CpuTemp].State);
        Assert.Equal("idle", _sink.Last.Metrics[MetricKeys.GpuTemp].State);
    }

    [Fact]
    public void Sampler_Hidden_UsesSlowPeriodAndKeepsHistory()
    {
        var s = NewSampler();
        _sensors.Set();
        Assert.Equal(TimeSpan.FromMilliseconds(500), s.CurrentPeriod);
        s.SetHidden(true);
        Assert.Equal(TimeSpan.FromSeconds(2), s.CurrentPeriod);
        TickFor(s, 60, step: 2);       // 30 ticks
        Assert.Equal(30, _sink.Last.History[HistoryKeys.Cpu].Count);
        s.SetHidden(false);
        Assert.Equal(TimeSpan.FromMilliseconds(500), s.CurrentPeriod);
    }

    [Fact]
    public void History_TrimmedTo60Seconds()
    {
        var s = NewSampler();
        _sensors.Set();
        TickFor(s, 90);
        Assert.Equal(120, _sink.Last.History[HistoryKeys.Cpu].Count);   // 60 s at 500 ms
    }

    [Fact]
    public void Peaks_TrackSessionMax()
    {
        var s = NewSampler();
        _sensors.Set(gpuTemp: 70); s.Tick();
        _sensors.Set(gpuTemp: 79); s.Tick();
        _sensors.Set(gpuTemp: 72); s.Tick();
        Assert.Equal(79, _sink.Last.Peaks[MetricKeys.GpuTemp]);
    }

    [Fact]
    public void UnavailableSensor_IsNullNotZero()
    {
        var s = NewSampler();
        _sensors.Snapshot = HardwareSnapshot.Empty with { Fans = [new FanReading("CPU", 1200), new FanReading("CASE", null)] };
        s.Tick();
        Assert.Equal("unknown", _sink.Last.Metrics[MetricKeys.GpuTemp].State);
        Assert.Null(_sink.Last.Metrics[MetricKeys.GpuTemp].Value);
        Assert.DoesNotContain(_sink.Last.Fans, f => f.Rpm == 0);
        Assert.DoesNotContain(_sink.Last.Fans, f => f.Label == "CASE");
    }

    [Fact]
    public void FpsAbsoluteMode_UsesSettingsThresholds()
    {
        var s = NewSampler(Settings.Default with { FpsAbsolute = true });
        _sensors.Set();
        _detector.Candidate = new GameCandidate(1, "g.exe");
        _fps.Reading = new FpsReading(55, 54);
        s.Tick(); _clock.Advance(0.5); s.Tick();
        Assert.Equal("hot", _sink.Last.Metrics[MetricKeys.Fps].State);
    }

    [Fact]
    public void DriverAvailability_IsForwarded()
    {
        var s = NewSampler();
        _sensors.DriverAvailable = false;
        s.Tick();
        Assert.False(_sink.Last.DriverAvailable);
    }
    [Fact]
    public void ActiveGame_IsKept_WhenAnotherAppTakesForeground()
    {
        var s = NewSampler();
        _sensors.Set(gpuLoad: 95);
        _detector.Candidate = new GameCandidate(42, "Cyberpunk2077.exe");
        TickFor(s, 4);
        _detector.Candidate = new GameCandidate(7, "notepad.exe");
        TickFor(s, 6);
        Assert.Equal(42, _fps.Tracked);
        Assert.Equal("Cyberpunk2077.exe", _sink.Last.ModeTag);
        Assert.DoesNotContain(7, _fps.TrackCalls);
    }

    [Fact]
    public void NewCandidate_ReplacesGame_AfterBeingSeenFor10s()
    {
        var s = NewSampler();
        _sensors.Set(gpuLoad: 95);
        _detector.Candidate = new GameCandidate(42, "Cyberpunk2077.exe");
        TickFor(s, 4);
        _detector.Candidate = new GameCandidate(43, "Doom.exe");
        TickFor(s, 12);
        Assert.Equal(43, _fps.Tracked);
        Assert.Equal("Doom.exe", _sink.Last.ModeTag);
    }
    [Theory]
    [InlineData(0, 250)]
    [InlineData(-5, 250)]
    [InlineData(100000, 2000)]
    [InlineData(1000, 1000)]
    public void RefreshMs_IsClampedTo250To2000(int requested, int expectedMs)
    {
        var s = NewSampler(Settings.Default with { RefreshMs = requested });
        Assert.Equal(TimeSpan.FromMilliseconds(expectedMs), s.CurrentPeriod);
    }

    [Fact]
    public void RemovedDisk_HistoryDropsAfterWindow()
    {
        var s = NewSampler();
        var disk = new DiskReading("USB", 10, 1, 5, null, null);
        _sensors.Set();
        _sensors.Snapshot = _sensors.Snapshot with { Disks = [disk] };
        TickFor(s, 2);
        Assert.True(_sink.Last.History.ContainsKey(HistoryKeys.DiskRead("USB")));
        _sensors.Snapshot = _sensors.Snapshot with { Disks = [] };
        TickFor(s, 61);
        Assert.False(_sink.Last.History.ContainsKey(HistoryKeys.DiskRead("USB")));
        Assert.True(_sink.Last.History.ContainsKey(HistoryKeys.Cpu));
    }

    [Fact]
    public void History_IsRoundedToOneDecimal()
    {
        var s = NewSampler();
        _sensors.Set(cpuLoad: 33.333333);
        s.Tick();
        Assert.Equal(33.3, _sink.Last.History[HistoryKeys.Cpu][^1]);
    }
}
