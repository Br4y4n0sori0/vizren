using System.Diagnostics;
using Cockpit.Application.Ports;
using Cockpit.Domain.Rules;

namespace Cockpit.Infrastructure.Fps;

public interface IRunningProcess : IDisposable
{
    bool HasExited { get; }
}

public interface IProcessRunner
{
    IRunningProcess Start(string exe, string args, Action<string> onLine, Action onExit);
}

/// <summary>
/// Runs the PresentMon console build against one process and feeds frame times into <see cref="FpsStats"/>.
/// Restarts after a crash with a 5 s back-off, at most 3 starts per target.
/// </summary>
public sealed class PresentMonTracker(string exePath, IProcessRunner runner, Func<TimeSpan> clock) : IFpsSource, IDisposable
{
    // Flags verified against `PresentMon.exe --help` of the bundled 2.6.1 console build.
    private const string ArgsFormat = "--process_id {0} --output_stdout --no_console_stats --v2_metrics --no_track_input --stop_existing_session --terminate_on_proc_exit --session_name Cockpit";
    public static readonly TimeSpan RestartDelay = TimeSpan.FromSeconds(5);
    public const int MaxStartsPerTarget = 3;

    private readonly object _gate = new();
    private readonly FpsStats _stats = new(TimeSpan.FromSeconds(30));
    private PresentMonCsvParser _parser = new();
    private IRunningProcess? _process;
    private int? _target;
    private int _starts;
    private TimeSpan? _exitedAt;
    private bool _disposed;

    public void Track(int? processId)
    {
        lock (_gate)
        {
            if (_disposed || processId == _target) return;
            Stop();
            _target = processId;
            _starts = 0;
            if (processId is not null) StartLocked();
        }
    }

    public FpsReading? Current()
    {
        lock (_gate)
        {
            if (_target is null) return null;
            if (_process is null || _process.HasExited)
            {
                if (_exitedAt is { } at && _starts < MaxStartsPerTarget && clock() - at >= RestartDelay) StartLocked();
                return null;
            }
            return _stats.Current(clock());
        }
    }

    private void StartLocked()
    {
        _starts++;
        _exitedAt = null;
        _parser = new PresentMonCsvParser();
        _stats.Clear();
        var target = _target;
        try
        {
            _process = runner.Start(exePath, string.Format(ArgsFormat, target), OnLine, () => OnExit(target));
        }
        catch
        {
            _process = null;
            _exitedAt = clock();
        }
    }

    private void OnLine(string line)
    {
        lock (_gate)
        {
            if (_parser.TryParse(line, out var frame)) _stats.AddFrame(clock(), frame.FrameTimeMs);
        }
    }

    private void OnExit(int? target)
    {
        lock (_gate)
        {
            if (target == _target) _exitedAt = clock();
        }
    }

    private void Stop()
    {
        _process?.Dispose();
        _process = null;
        _exitedAt = null;
        _stats.Clear();
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _target = null;
            Stop();
        }
    }
}

/// <summary>Real process runner: hidden window, stdout read line by line, killed on dispose.</summary>
public sealed class ProcessRunner : IProcessRunner
{
    public IRunningProcess Start(string exe, string args, Action<string> onLine, Action onExit)
    {
        var p = new Process
        {
            StartInfo = new ProcessStartInfo(exe, args)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            },
            EnableRaisingEvents = true,
        };
        p.OutputDataReceived += (_, e) => { if (e.Data is not null) onLine(e.Data); };
        p.Exited += (_, _) => onExit();
        p.Start();
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();
        return new Running(p);
    }

    private sealed class Running(Process p) : IRunningProcess
    {
        public bool HasExited
        {
            get { try { return p.HasExited; } catch { return true; } }
        }

        public void Dispose()
        {
            try { if (!p.HasExited) p.Kill(entireProcessTree: true); } catch { }
            p.Dispose();
        }
    }
}
