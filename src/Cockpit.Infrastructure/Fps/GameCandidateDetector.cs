using System.Diagnostics;
using System.Runtime.InteropServices;
using Cockpit.Application.Ports;

namespace Cockpit.Infrastructure.Fps;

/// <summary>
/// Cheap game pre-filter: the foreground window covers its monitor (fullscreen or borderless)
/// or the GPU is busy (≥ 40% 3D), and the process is not a known non-game.
/// </summary>
public sealed class GameCandidateDetector : IGameCandidateDetector
{
    public const double GpuLoadThreshold = 40;

    private static readonly HashSet<string> Excluded = new(StringComparer.OrdinalIgnoreCase)
    {
        // shell and this app
        "explorer.exe", "Cockpit.Host.exe", "ShellExperienceHost.exe", "StartMenuExperienceHost.exe", "SearchHost.exe", "LockApp.exe",
        "ApplicationFrameHost.exe", "TextInputHost.exe", "dwm.exe",
        // browsers
        "chrome.exe", "msedge.exe", "firefox.exe", "brave.exe", "opera.exe", "vivaldi.exe", "arc.exe",
        // terminals and IDEs
        "WindowsTerminal.exe", "cmd.exe", "powershell.exe", "pwsh.exe", "conhost.exe", "Code.exe", "devenv.exe", "rider64.exe", "idea64.exe",
        // media and chat
        "vlc.exe", "mpc-hc64.exe", "Spotify.exe", "Discord.exe", "Teams.exe", "ms-teams.exe", "Claude.exe", "obs64.exe",
    };

    private readonly int _ownPid = Environment.ProcessId;

    public static bool IsCandidate(string exeName, bool fullscreen, double? gpuLoad) =>
        !Excluded.Contains(exeName) && (fullscreen || gpuLoad >= GpuLoadThreshold);

    public GameCandidate? Poll(double? gpuLoad)
    {
        try
        {
            var hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return null;
            GetWindowThreadProcessId(hwnd, out var pid);
            if (pid == 0 || pid == _ownPid) return null;

            using var process = Process.GetProcessById((int)pid);
            var exe = process.ProcessName + ".exe";
            return IsCandidate(exe, CoversMonitor(hwnd), gpuLoad) ? new GameCandidate((int)pid, exe) : null;
        }
        catch
        {
            return null;
        }
    }

    private static bool CoversMonitor(IntPtr hwnd)
    {
        if (!GetWindowRect(hwnd, out var w)) return false;
        var monitor = MonitorFromWindow(hwnd, 2 /* MONITOR_DEFAULTTONEAREST */);
        var info = new MonitorInfo { cbSize = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref info)) return false;
        var m = info.rcMonitor;
        return w.Left <= m.Left && w.Top <= m.Top && w.Right >= m.Right && w.Bottom >= m.Bottom;
    }

    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct MonitorInfo { public int cbSize; public Rect rcMonitor, rcWork; public uint dwFlags; }

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out Rect rect);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfo info);
}

/// <summary>Running developer tools, ordered by recent CPU use (for the work-mode tag).</summary>
public sealed class DevToolScanner : IDevToolScanner
{
    private static readonly string[] Names = ["claude", "node", "dotnet", "code", "git", "python", "cargo"];
    private readonly Dictionary<int, TimeSpan> _lastCpu = new();

    public static bool IsDevTool(string processName) => Names.Contains(processName, StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<string> TopDevTools(int count)
    {
        var usage = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<int>();
        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                if (!IsDevTool(p.ProcessName)) continue;
                try
                {
                    var cpu = p.TotalProcessorTime;
                    var delta = _lastCpu.TryGetValue(p.Id, out var prev) ? (cpu - prev).TotalMilliseconds : 0;
                    _lastCpu[p.Id] = cpu;
                    seen.Add(p.Id);
                    var name = p.ProcessName.ToLowerInvariant();
                    usage[name] = usage.GetValueOrDefault(name) + delta;
                }
                catch { /* access denied or exited */ }
            }
        }
        foreach (var gone in _lastCpu.Keys.Where(id => !seen.Contains(id)).ToList()) _lastCpu.Remove(gone);
        return usage.OrderByDescending(u => u.Value).ThenBy(u => u.Key).Take(count).Select(u => u.Key).ToList();
    }
}
