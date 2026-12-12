using Cockpit.Application.Ports;
using Cockpit.Domain.History;
using Cockpit.Domain.Metrics;
using Cockpit.Domain.Rules;

namespace Cockpit.Application;

/// <summary>
/// One sampling step: read sensors, decide mode, classify metrics, evaluate alerts,
/// keep 60 s of history and publish a <see cref="UiFrame"/>.
/// </summary>
public sealed class Sampler
{
    public static readonly TimeSpan HiddenPeriod = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan DetectorPeriod = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan GameLostAfter = TimeSpan.FromSeconds(10);
    public static readonly TimeSpan HistoryWindow = TimeSpan.FromSeconds(60);
    private const int DevToolCount = 3;

    private readonly ISensorSource _sensors;
    private readonly IFpsSource _fps;
    private readonly IGameCandidateDetector _detector;
    private readonly IDevToolScanner _devTools;
    private readonly IUiSink _sink;
    private readonly IClock _clock;

    private readonly ModeDecider _modes = new();
    private readonly ThrottleDetector _gpuThrottle = new();
    private readonly ThrottleDetector _cpuThrottle = new();
    private readonly AlertEvaluator _alerts = new();
    private readonly PeakTracker _peaks = new();
    private readonly Dictionary<string, Queue<(TimeSpan At, double? Value)>> _history = new();

    private Settings _settings = Settings.Default;
    private StateTracker _gpuTemp = null!, _gpuHotspot = null!, _cpuTemp = null!, _fpsAbsolute = null!;
    private bool _hidden;
    private TimeSpan? _lastPoll;
    private GameCandidate? _game;
    private TimeSpan _gameLastSeen;
    private GameCandidate? _pending;
    private TimeSpan _pendingSince;
    private IReadOnlyList<string> _devToolNames = [];

    public Sampler(ISensorSource sensors, IFpsSource fps, IGameCandidateDetector detector, IDevToolScanner devTools,
        IUiSink sink, IClock clock, Settings settings)
    {
        _sensors = sensors;
        _fps = fps;
        _detector = detector;
        _devTools = devTools;
        _sink = sink;
        _clock = clock;
        ApplySettings(settings);
    }

    public TimeSpan CurrentPeriod => _hidden ? HiddenPeriod : TimeSpan.FromMilliseconds(Math.Clamp(_settings.RefreshMs, MinRefreshMs, MaxRefreshMs));

    public const int MinRefreshMs = 250, MaxRefreshMs = 2000;

    public void SetHidden(bool hidden) => _hidden = hidden;

    public void ApplySettings(Settings settings)
    {
        _settings = settings;
        _gpuTemp = new StateTracker(settings.Thresholds.GpuTemp);
        _gpuHotspot = new StateTracker(settings.Thresholds.GpuHotspot);
        _cpuTemp = new StateTracker(settings.Thresholds.CpuTemp);
        _fpsAbsolute = new StateTracker(new ThresholdBand(settings.FpsWarn, settings.FpsHot, 5, LowerIsWorse: true));
        if (!settings.AutoDetectGames) SetGame(null);
    }

    public void Tick()
    {
        var now = _clock.Now;
        var s = _sensors.Read();

        UpdateGame(now, s.Gpu.LoadPct);
        var mode = _modes.Decide(now, _game is not null, s.Cpu.LoadPct, s.Gpu.LoadPct);
        var fps = _game is not null ? _fps.Current() : null;

        var gpuTempState = _gpuTemp.Update(s.Gpu.TempC);
        var gpuHotState = _gpuHotspot.Update(s.Gpu.HotspotC);
        var cpuTempState = _cpuTemp.Update(s.Cpu.TempC);
        var fpsState = _settings.FpsAbsolute ? _fpsAbsolute.Update(fps?.Average) : FpsStats.Classify(fps);
        var ramState = Ratio(s.Memory.UsedGb, s.Memory.TotalGb);
        var vramState = Ratio(s.Gpu.VramUsedGb, s.Gpu.VramTotalGb);

        var gpuThermal = Worst(gpuTempState, gpuHotState);
        var gpuThrottling = _gpuThrottle.Update(now, s.Gpu.ClockMhz, s.Gpu.LoadPct, gpuThermal);
        var cpuThrottling = _cpuThrottle.Update(now, s.Cpu.ClockMhz, s.Cpu.LoadPct, cpuTempState);

        var states = new Dictionary<MetricId, MetricState>
        {
            [MetricId.GpuTemp] = gpuTempState,
            [MetricId.GpuHotspot] = gpuHotState,
            [MetricId.CpuTemp] = cpuTempState,
            [MetricId.Fps] = fpsState,
            [MetricId.Ram] = ramState,
            [MetricId.Vram] = vramState,
        };
        var alert = _alerts.Evaluate(states, s, gpuThrottling, cpuThrottling, _gpuThrottle.RecentMaxClock, _cpuThrottle.RecentMaxClock);

        _peaks.Observe(MetricId.GpuTemp, s.Gpu.TempC);
        _peaks.Observe(MetricId.CpuTemp, s.Cpu.TempC);
        RecordHistory(now, s);

        var gpuIdle = mode == AppMode.Idle || s.Gpu.LoadPct < ModeDecider.IdleLoadPct;
        var cpuIdle = mode == AppMode.Idle;

        var metrics = new Dictionary<string, MetricView>
        {
            [MetricKeys.GpuTemp] = View(s.Gpu.TempC, gpuTempState, gpuIdle),
            [MetricKeys.GpuHotspot] = View(s.Gpu.HotspotC, gpuHotState, gpuIdle),
            [MetricKeys.GpuLoad] = View(s.Gpu.LoadPct, gpuTempState, gpuIdle),
            [MetricKeys.GpuPower] = View(s.Gpu.PowerW, gpuTempState, gpuIdle),
            [MetricKeys.GpuClock] = View(s.Gpu.ClockMhz, gpuTempState, gpuIdle),
            [MetricKeys.CpuTemp] = View(s.Cpu.TempC, cpuTempState, cpuIdle),
            [MetricKeys.CpuLoad] = View(s.Cpu.LoadPct, cpuTempState, cpuIdle),
            [MetricKeys.CpuPower] = View(s.Cpu.PowerW, cpuTempState, cpuIdle),
            [MetricKeys.CpuClock] = View(s.Cpu.ClockMhz, cpuTempState, cpuIdle),
            [MetricKeys.Fps] = View(fps?.Average, fpsState, false),
            [MetricKeys.FpsLow] = View(fps?.OnePercentLow, fpsState, false),
            [MetricKeys.Ram] = View(s.Memory.UsedGb, ramState, false),
            [MetricKeys.Vram] = View(s.Gpu.VramUsedGb, vramState, false),
        };

        _sink.Publish(new UiFrame(
            Mode: mode.ToString().ToLowerInvariant(),
            ModeTag: ModeTag(mode),
            DriverAvailable: _sensors.DriverAvailable,
            Metrics: metrics,
            Fans: s.Fans.Where(f => f.Rpm is not null).Select(f => new FanView(f.Label, f.Rpm)).ToList(),
            Threads: s.Cpu.ThreadLoadPct,
            Peaks: new Dictionary<string, double?>
            {
                [MetricKeys.GpuTemp] = _peaks.Peak(MetricId.GpuTemp),
                [MetricKeys.CpuTemp] = _peaks.Peak(MetricId.CpuTemp),
            },
            Alert: alert is null ? null : new AlertView(alert.Title, alert.Detail),
            History: _history.ToDictionary(h => h.Key, h => (IReadOnlyList<double?>)h.Value.Select(p => p.Value).ToList()),
            Details: new PerfDetails(s.Cpu, s.Gpu, s.Memory, s.Disks, s.Networks)));
    }

    private void UpdateGame(TimeSpan now, double? gpuLoad)
    {
        if (_lastPoll is { } last && now - last < DetectorPeriod)
        {
            ExpireGame(now);
            return;
        }
        _lastPoll = now;
        _devToolNames = _devTools.TopDevTools(DevToolCount);
        if (!_settings.AutoDetectGames) return;

        var candidate = _detector.Poll(gpuLoad);
        if (candidate is null || candidate.ProcessId == _game?.ProcessId)
        {
            _pending = null;
            if (candidate is not null) _gameLastSeen = now;
            ExpireGame(now);
            return;
        }
        if (_game is null)
        {
            _gameLastSeen = now;
            SetGame(candidate);
            return;
        }
        // Another app is in front while a game is active: keep the game until it is lost,
        // or until the newcomer has stayed the candidate for GameLostAfter.
        if (_pending?.ProcessId != candidate.ProcessId)
        {
            _pending = candidate;
            _pendingSince = now;
        }
        if (now - _pendingSince >= GameLostAfter)
        {
            _pending = null;
            _gameLastSeen = now;
            SetGame(candidate);
            return;
        }
        ExpireGame(now);
    }

    private void ExpireGame(TimeSpan now)
    {
        if (_game is not null && now - _gameLastSeen >= GameLostAfter) SetGame(null);
    }

    private void SetGame(GameCandidate? game)
    {
        if (_game?.ProcessId == game?.ProcessId) return;
        _game = game;
        _fps.Track(game?.ProcessId);
    }

    private string ModeTag(AppMode mode) => mode switch
    {
        AppMode.Gaming => _game!.ExeName,
        _ when _devToolNames.Count > 0 => string.Join(" · ", _devToolNames),
        _ => "no game",
    };

    private void RecordHistory(TimeSpan now, HardwareSnapshot s)
    {
        Push(HistoryKeys.Cpu, s.Cpu.LoadPct);
        Push(HistoryKeys.CpuTemp, s.Cpu.TempC);
        Push(HistoryKeys.Gpu, s.Gpu.LoadPct);
        Push(HistoryKeys.GpuTemp, s.Gpu.TempC);
        Push(HistoryKeys.Ram, s.Memory.UsedGb);
        foreach (var d in s.Disks)
        {
            Push(HistoryKeys.DiskRead(d.Name), d.ReadMBs);
            Push(HistoryKeys.DiskWrite(d.Name), d.WriteMBs);
        }
        foreach (var n in s.Networks)
        {
            Push(HistoryKeys.NetRecv(n.Name), n.RecvMbps);
            Push(HistoryKeys.NetSend(n.Name), n.SendMbps);
        }

        // Devices that disappeared (USB drive, adapter) stop being pushed: age their series out, then drop the key.
        foreach (var (key, q) in _history.ToList())
        {
            while (q.Count > 0 && q.Peek().At <= now - HistoryWindow) q.Dequeue();
            if (q.Count == 0) _history.Remove(key);
        }

        void Push(string key, double? value)
        {
            if (!_history.TryGetValue(key, out var q)) _history[key] = q = new();
            // One decimal is plenty for a chart and keeps the per-frame JSON small.
            q.Enqueue((now, value is double v ? Math.Round(v, 1) : null));
        }
    }

    private static MetricView View(double? value, MetricState state, bool idle)
    {
        if (value is null) return new MetricView(null, "unknown");
        if (idle && state == MetricState.Ok) state = MetricState.Idle;
        return new MetricView(value, state.ToString().ToLowerInvariant());
    }

    /// <summary>Usage ratio: warn ≥ 75%, hot ≥ 90%.</summary>
    private static MetricState Ratio(double? used, double? total)
    {
        if (used is not double u || total is not double t || t <= 0) return MetricState.Unknown;
        var r = u / t;
        return r >= 0.90 ? MetricState.Hot : r >= 0.75 ? MetricState.Warn : MetricState.Ok;
    }

    private static MetricState Worst(MetricState a, MetricState b) => (MetricState)Math.Max((int)a, (int)b);
}
