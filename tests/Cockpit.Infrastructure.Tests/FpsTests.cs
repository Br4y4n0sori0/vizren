using Cockpit.Infrastructure.Fps;

namespace Cockpit.Infrastructure.Tests;

public class PresentMonCsvParserTests
{
    private static string[] Fixture() => File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Fixtures", "presentmon-stdout.csv"));

    [Fact]
    public void Parser_ReadsFrameTimeByHeader()
    {
        var p = new PresentMonCsvParser();
        var lines = Fixture();
        Assert.False(p.TryParse(lines[0], out _));          // header
        Assert.True(p.TryParse(lines[1], out var f));
        Assert.Equal(8.333, f.FrameTimeMs, 3);
        Assert.Equal(TimeSpan.FromMilliseconds(1000), f.Timestamp);
    }

    [Fact]
    public void Parser_NA_IsSkipped()
    {
        var p = new PresentMonCsvParser();
        var lines = Fixture();
        p.TryParse(lines[0], out _);
        Assert.False(p.TryParse(lines[3], out _));
        Assert.True(p.TryParse(lines[4], out var f));
        Assert.Equal(16.667, f.FrameTimeMs, 3);
    }

    [Fact]
    public void Parser_V1ColumnNames_Supported()
    {
        var p = new PresentMonCsvParser();
        p.TryParse("Application,ProcessID,TimeInSeconds,MsBetweenPresents", out _);
        Assert.True(p.TryParse("game.exe,1,2.5,10.0", out var f));
        Assert.Equal(TimeSpan.FromSeconds(2.5), f.Timestamp);
        Assert.Equal(10.0, f.FrameTimeMs, 3);
    }

    [Fact]
    public void Parser_PresentMon261Header_Supported()
    {
        var p = new PresentMonCsvParser();
        Assert.False(p.TryParse("warning: PresentMon requires elevated privilege in order to query processes that are", out _));
        p.TryParse("Application,ProcessID,SwapChainAddress,PresentRuntime,SyncInterval,PresentFlags,AllowsTearing,PresentMode,CPUStartTime,FrameTime,CPUBusy,CPUWait,GPULatency,GPUTime,GPUBusy,GPUWait,DisplayLatency,DisplayedTime,AnimationError,AnimationTime,MsFlipDelay,AllInputToPhotonLatency,ClickToPhotonLatency", out _);
        Assert.True(p.TryParse("game.exe,10,0x1,DXGI,0,0,1,Hardware: Independent Flip,1500.5,6.944,5,1,2,6,6,0,12,6.944,0,0,0,NA,NA", out var f));
        Assert.Equal(6.944, f.FrameTimeMs, 3);
        Assert.Equal(TimeSpan.FromMilliseconds(1500.5), f.Timestamp);
    }

    [Fact]
    public void Parser_DataBeforeHeader_IsIgnored() =>
        Assert.False(new PresentMonCsvParser().TryParse("game.exe,1,2.5,10.0", out _));
}

public class PresentMonTrackerTests
{
    private sealed class FakeProcess : IRunningProcess
    {
        public bool Killed { get; private set; }
        public bool HasExited { get; set; }
        /// <summary>Runs inside Dispose, like Process.Dispose waiting for its output reader thread.</summary>
        public Action? OnDispose;
        public void Dispose() { OnDispose?.Invoke(); Killed = true; HasExited = true; }
    }

    private sealed class FakeRunner : IProcessRunner
    {
        public List<string> StartedArgs { get; } = new();
        public Action<string>? OnLine;
        public Action? OnExit;
        public FakeProcess? Last;
        public IRunningProcess Start(string exe, string args, Action<string> onLine, Action onExit)
        {
            StartedArgs.Add(args);
            OnLine = onLine;
            OnExit = onExit;
            return Last = new FakeProcess();
        }
    }

    private TimeSpan _now;
    private readonly FakeRunner _runner = new();
    private PresentMonTracker NewTracker() => new("PresentMon.exe", _runner, () => _now);

    [Fact]
    public void Tracker_StartsWithTargetPid()
    {
        var t = NewTracker();
        t.Track(4242);
        var args = Assert.Single(_runner.StartedArgs);
        Assert.Contains("--process_id 4242", args);
        Assert.Contains("--output_stdout", args);
        Assert.Contains("--no_console_stats", args);
        Assert.Contains("--v2_metrics", args);
    }

    [Fact]
    public void Tracker_FeedsFpsStats()
    {
        var t = NewTracker();
        t.Track(4242);
        _runner.OnLine!("Application,ProcessID,CPUStartTime,FrameTime");
        for (int i = 0; i < 100; i++) { _now = TimeSpan.FromMilliseconds(i * 10); _runner.OnLine!($"g.exe,4242,{i * 10},10.0"); }
        var r = t.Current();
        Assert.NotNull(r);
        Assert.Equal(100, r!.Average, 0);
    }

    [Fact]
    public void Tracker_TrackNull_KillsProcess()
    {
        var t = NewTracker();
        t.Track(4242);
        var p = _runner.Last!;
        t.Track(null);
        Assert.True(p.Killed);
        Assert.Null(t.Current());
    }

    [Fact]
    public async Task Tracker_Stop_DoesNotDeadlockWithPendingOutputLine()
    {
        var t = NewTracker();
        t.Track(4242);
        // Disposing the process waits for the reader thread, which is delivering one last line.
        _runner.Last!.OnDispose = () =>
        {
            var reader = new Thread(() => _runner.OnLine!("game.exe,1,0x1,DXGI,0,0,1,x,1,6.9")) { IsBackground = true };
            reader.Start();
            reader.Join();
        };
        _runner.Last.HasExited = false;

        var stop = Task.Run(() => t.Track(null));
        var finished = await Task.WhenAny(stop, Task.Delay(TimeSpan.FromSeconds(3)));
        Assert.True(finished == stop, "Track(null) deadlocked");
        Assert.True(_runner.Last.Killed);
    }

    [Fact]
    public void Tracker_AfterDispose_NeverStarts()
    {
        var t = NewTracker();
        t.Dispose();
        t.Track(4242);
        Assert.Empty(_runner.StartedArgs);
        Assert.Null(t.Current());
    }

    [Fact]
    public void Tracker_SamePid_DoesNotRestart()
    {
        var t = NewTracker();
        t.Track(4242);
        t.Track(4242);
        Assert.Single(_runner.StartedArgs);
    }

    [Fact]
    public void Tracker_ProcessCrash_BacksOffAndReportsNull()
    {
        var t = NewTracker();
        t.Track(4242);
        _runner.Last!.HasExited = true;
        _runner.OnExit!();
        Assert.Null(t.Current());

        _now = TimeSpan.FromSeconds(4);
        t.Current();
        Assert.Single(_runner.StartedArgs);                 // too early

        _now = TimeSpan.FromSeconds(5);
        t.Current();
        Assert.Equal(2, _runner.StartedArgs.Count);         // restart after 5 s

        for (int i = 0; i < 5; i++)
        {
            _runner.Last!.HasExited = true;
            _runner.OnExit!();
            _now += TimeSpan.FromSeconds(6);
            t.Current();
        }
        Assert.Equal(3, _runner.StartedArgs.Count);         // max 3 starts per target
    }
}

public class GameDetectionRulesTests
{
    [Theory]
    [InlineData("chrome.exe")]
    [InlineData("msedge.exe")]
    [InlineData("explorer.exe")]
    [InlineData("Code.exe")]
    [InlineData("WindowsTerminal.exe")]
    [InlineData("Cockpit.Host.exe")]
    public void Detector_ExcludesBrowserAndTools(string exe) =>
        Assert.False(GameCandidateDetector.IsCandidate(exe, fullscreen: true, gpuLoad: 99));

    [Fact]
    public void Detector_Fullscreen_IsCandidate() =>
        Assert.True(GameCandidateDetector.IsCandidate("Cyberpunk2077.exe", fullscreen: true, gpuLoad: 5));

    [Fact]
    public void Detector_WindowedHighGpu_IsCandidate() =>
        Assert.True(GameCandidateDetector.IsCandidate("game.exe", fullscreen: false, gpuLoad: 40));

    [Fact]
    public void Detector_WindowedLowGpu_IsNot() =>
        Assert.False(GameCandidateDetector.IsCandidate("game.exe", fullscreen: false, gpuLoad: 39));

    [Theory]
    [InlineData("claude", true)]
    [InlineData("Node", true)]
    [InlineData("DOTNET", true)]
    [InlineData("chrome", false)]
    public void DevToolScanner_MatchesNamesCaseInsensitive(string name, bool expected) =>
        Assert.Equal(expected, DevToolScanner.IsDevTool(name));
}
