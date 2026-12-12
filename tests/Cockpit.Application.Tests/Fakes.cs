using Cockpit.Application.Ports;
using Cockpit.Domain.Metrics;
using Cockpit.Domain.Rules;

namespace Cockpit.Application.Tests;

internal sealed class FakeClock : IClock
{
    public TimeSpan Now { get; set; }
    public void Advance(double seconds) => Now += TimeSpan.FromSeconds(seconds);
}

internal sealed class FakeSensors : ISensorSource
{
    public HardwareSnapshot Snapshot { get; set; } = HardwareSnapshot.Empty;
    public bool DriverAvailable { get; set; } = true;
    public HardwareSnapshot Read() => Snapshot;

    public void Set(double? gpuTemp = 60, double? gpuLoad = 50, double? cpuTemp = 55, double? cpuLoad = 30, double? hotspot = 70) =>
        Snapshot = HardwareSnapshot.Empty with
        {
            Gpu = HardwareSnapshot.Empty.Gpu with { TempC = gpuTemp, LoadPct = gpuLoad, HotspotC = hotspot, ClockMhz = 2500 },
            Cpu = HardwareSnapshot.Empty.Cpu with { TempC = cpuTemp, LoadPct = cpuLoad, ClockMhz = 4500 },
        };
}

internal sealed class FakeFps : IFpsSource
{
    public int? Tracked { get; private set; }
    public List<int?> TrackCalls { get; } = new();
    public FpsReading? Reading { get; set; }
    public void Track(int? processId) { Tracked = processId; TrackCalls.Add(processId); }
    public FpsReading? Current() => Tracked is null ? null : Reading;
}

internal sealed class FakeDetector : IGameCandidateDetector
{
    public GameCandidate? Candidate { get; set; }
    public int Polls { get; private set; }
    public GameCandidate? Poll(double? gpuLoad) { Polls++; return Candidate; }
}

internal sealed class FakeDevTools : IDevToolScanner
{
    public List<string> Names { get; set; } = new();
    public IReadOnlyList<string> TopDevTools(int count) => Names.Take(count).ToList();
}

internal sealed class FakeSink : IUiSink
{
    public List<UiFrame> Frames { get; } = new();
    public UiFrame Last => Frames[^1];
    public void Publish(UiFrame frame) => Frames.Add(frame);
}
