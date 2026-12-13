using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using Cockpit.Application;
using Cockpit.Infrastructure;
using Cockpit.Infrastructure.Fps;
using Cockpit.Infrastructure.Sensors;
using Cockpit.Infrastructure.Settings;
using Forms = System.Windows.Forms;

namespace Cockpit.Host;

public partial class App
{
    private SingleInstance? _instance;
    private MainWindow? _window;
    private TrayIcon? _tray;
    private WebBridge? _bridge;
    private Sampler? _sampler;
    private LhmSensorSource? _sensors;
    private PresentMonTracker? _fps;
    private readonly object _samplerGate = new();
    private readonly CancellationTokenSource _cts = new();
    private readonly JsonSettingsStore _store = new(JsonSettingsStore.DefaultPath);
    private ScheduledTaskStartup? _startup;
    private Settings _settings = Settings.Default;
    private DispatcherTimer? _visibilityTimer;
    private bool _hidden;
    private bool _exiting;
    private volatile bool _launchEnabled;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _instance = new SingleInstance();
        if (!_instance.IsFirst)
        {
            _instance.SignalFirst();
            Shutdown();
            return;
        }

        MigrateLegacySettings();
        _settings = _store.Load();
        _startup = new ScheduledTaskStartup(Environment.ProcessPath!);
        _ = Task.Run(() => _launchEnabled = SafeStartupEnabled());   // schtasks is slow: keep it off the UI thread

        _window = new MainWindow { Topmost = _settings.AlwaysOnTop };
        RestorePlacement(_window, _settings);
        _bridge = new WebBridge(Dispatcher, () => _window.Core);
        WireBridge();

        _tray = new TrayIcon(ShowWindow, SetTopMostFromTray, ExitApp, _settings.AlwaysOnTop);
        _instance.ListenForActivation(() => Dispatcher.InvokeAsync(ShowWindow));

        _window.StateChanged += (_, _) =>
        {
            if (_window.WindowState == WindowState.Minimized) _window.Hide();   // minimize goes to tray
            UpdateVisibility();
        };
        _window.Closing += (_, e) =>
        {
            // Alt+F4 or taskbar "Close window": exit cleanly instead of leaving a windowless process behind.
            if (_exiting) return;
            e.Cancel = true;
            ExitApp();
        };
        _window.Show();

        try
        {
            await _window.InitializeWebAsync(_bridge.OnMessage);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Vizren could not start its display (Microsoft Edge WebView2 Runtime missing or broken).\n\n" +
                "Install the WebView2 Runtime from Microsoft and start Vizren again.\n\n" + ex.Message,
                "Vizren", MessageBoxButton.OK, MessageBoxImage.Error);
            ExitApp();
            return;
        }

        _sensors = new LhmSensorSource();
        var presentMon = Path.Combine(AppContext.BaseDirectory, "tools", "PresentMon.exe");
        var clock = new StopwatchClock();
        _fps = new PresentMonTracker(presentMon, new ProcessRunner(), () => clock.Now);
        _sampler = new Sampler(_sensors, _fps, new GameCandidateDetector(), new DevToolScanner(), _bridge, clock, _settings);

        _visibilityTimer = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, (_, _) => UpdateVisibility(), Dispatcher);
        _visibilityTimer.Start();
        _ = Task.Run(() => SampleLoop(_cts.Token));
    }

    private void SampleLoop(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TimeSpan period;
            lock (_samplerGate)
            {
                try { _sampler!.Tick(); }
                catch (Exception ex) { Debug.WriteLine($"Sampler tick failed: {ex}"); }
                period = _sampler!.CurrentPeriod;
            }
            ct.WaitHandle.WaitOne(period);
        }
    }

    /// <summary>The app was called Cockpit before: carry its settings over once.</summary>
    private static void MigrateLegacySettings()
    {
        var legacy = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Cockpit", "settings.json");
        try
        {
            if (File.Exists(JsonSettingsStore.DefaultPath) || !File.Exists(legacy)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(JsonSettingsStore.DefaultPath)!);
            File.Copy(legacy, JsonSettingsStore.DefaultPath);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private void WireBridge()
    {
        _bridge!.Ready += () =>
        {
            _bridge.Send("settings", _settings with { LaunchWithWindows = _launchEnabled });
            _bridge.Send("monitors", Forms.Screen.AllScreens.Select((s, i) => new
            {
                deviceName = s.DeviceName,
                label = $"Monitor {i + 1} · {s.Bounds.Width}×{s.Bounds.Height}{(s.Primary ? " (primary)" : "")}",
            }));
        };
        _bridge.SaveSettings += ApplySettings;
        _bridge.WindowCommand += cmd =>
        {
            switch (cmd)
            {
                case "drag": _window!.BeginDrag(); break;
                case "minimize": _window!.WindowState = WindowState.Minimized; break;
                case "maximize": _window!.WindowState = _window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; break;
                case "close": ExitApp(); break;
            }
        };
        _bridge.OpenPawnIoPage += () => Process.Start(new ProcessStartInfo(PawnIoProbe.DownloadUrl) { UseShellExecute = true });
    }

    private void ApplySettings(Settings incoming)
    {
        var monitorChanged = incoming.MonitorDeviceName != _settings.MonitorDeviceName;
        _settings = incoming with { Placement = _settings.Placement };
        if (_launchEnabled != incoming.LaunchWithWindows)
        {
            var want = incoming.LaunchWithWindows;
            _ = Task.Run(() =>
            {
                try { _startup!.SetEnabled(want); }
                catch (Exception ex) { Debug.WriteLine(ex); }
                _launchEnabled = SafeStartupEnabled();
            });
        }
        SetTopMost(incoming.AlwaysOnTop);
        lock (_samplerGate) _sampler?.ApplySettings(_settings);
        if (monitorChanged) MoveToMonitor(_window!, _settings.MonitorDeviceName);
        _store.Save(_settings);
    }

    private bool SafeStartupEnabled()
    {
        try { return _startup!.IsEnabled(); } catch { return false; }
    }

    private void SetTopMostFromTray(bool on)
    {
        if (_settings.AlwaysOnTop == on) return;
        SetTopMost(on);
        _store.Save(_settings);
        _bridge?.Send("settings", _settings with { LaunchWithWindows = _launchEnabled });
    }

    private void SetTopMost(bool on)
    {
        _settings = _settings with { AlwaysOnTop = on };
        _window!.Topmost = on;
        _tray?.SetTopMost(on);
    }

    private void UpdateVisibility()
    {
        if (_window is null) return;
        var hidden = !_window.IsVisible || _window.WindowState == WindowState.Minimized || _window.IsCloaked();
        if (hidden == _hidden) return;
        _hidden = hidden;
        lock (_samplerGate) _sampler?.SetHidden(hidden);
        _bridge?.Send("visibility", new { hidden });
    }

    private void ShowWindow()
    {
        _window!.Show();
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        _window.Activate();
        UpdateVisibility();
    }

    private static void RestorePlacement(Window w, Settings s)
    {
        if (s.Placement is { } p && Forms.Screen.AllScreens.Any(sc => sc.WorkingArea.IntersectsWith(new System.Drawing.Rectangle((int)p.Left, (int)p.Top, (int)p.Width, (int)p.Height))))
        {
            w.WindowStartupLocation = WindowStartupLocation.Manual;
            (w.Left, w.Top, w.Width, w.Height) = (p.Left, p.Top, p.Width, p.Height);
            return;
        }
        if (s.MonitorDeviceName is not null) MoveToMonitor(w, s.MonitorDeviceName);
        else w.WindowStartupLocation = WindowStartupLocation.CenterScreen;
    }

    private static void MoveToMonitor(Window w, string? deviceName)
    {
        var screen = Forms.Screen.AllScreens.FirstOrDefault(s => s.DeviceName == deviceName) ?? Forms.Screen.PrimaryScreen!;
        var area = screen.WorkingArea;
        w.WindowStartupLocation = WindowStartupLocation.Manual;
        w.Left = area.Left + Math.Max(0, (area.Width - w.Width) / 2);
        w.Top = area.Top + Math.Max(0, (area.Height - w.Height) / 2);
    }

    private void SavePlacement()
    {
        if (_window is null || _window.WindowState != WindowState.Normal) return;
        _settings = _settings with { Placement = new WindowPlacement(_window.Left, _window.Top, _window.Width, _window.Height) };
        _store.Save(_settings);
    }

    private void ExitApp()
    {
        if (_exiting) return;
        _exiting = true;
        SavePlacement();
        _cts.Cancel();
        _visibilityTimer?.Stop();
        _tray?.Dispose();
        _fps?.Dispose();
        lock (_samplerGate) _sensors?.Dispose();
        _instance?.Dispose();
        Shutdown();
    }
}
