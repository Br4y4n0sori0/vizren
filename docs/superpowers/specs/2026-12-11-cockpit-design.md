# Cockpit — Hardware Monitor Design

Date: 2026-12-11
Status: Approved 2026-12-11 (runtime bumped .NET 8 → .NET 10: .NET 8 support ended Nov 2026)
Mockup: `.superpowers/brainstorm/1241-1797047409/content/full-app-v2.html` (approved visual reference)

## 1. Intent

The user dislikes existing hardware monitoring apps (HWiNFO, Afterburner, vendor suites): visuals are basic, graphs are hard to read, and tables are full of irrelevant data. They want an app that shows **only what matters**, readable **at a glance**, **reactive and eye-catching**.

Primary use: a window on a **second monitor** while **gaming** or **working with Claude Code**.

Target machine (detected): AMD Ryzen 7 5800XT (8C/16T), AMD Radeon RX 6600 XT (8 GB), 48 GB RAM, desktop, Windows 11.

## 2. Goals, non-goals, anti-goals

**Goals**
- Show the state of the machine without reading numbers: color + motion carry the state (ok / warn / hot).
- Two views: **Cockpit** (gauges, at-a-glance) and **Performance** (Task Manager-style history per device).
- Automatic context: gaming layout when a game is running, work layout otherwise.
- Clear alert when something crosses its limit (banner, pulsing window edge, needle in red zone).

**Non-goals (v1)**
- Controlling fans, TDP, clocks or RGB. Monitor only.
- In-game overlay. The window lives on a second monitor.
- Cross-platform. Windows only.
- Logging/exporting history to files, cloud sync, multiple machines.

**Anti-goals** (failure even if it works)
- Becoming another table of 200 sensors.
- Noticeable CPU/GPU overhead: it must not cost FPS. Budget covers the **whole app including WebView2 renderer processes**: < 2% CPU average, < 300 MB RAM total. *(Builder call: original 150 MB was unrealistic with WebView2.)* When budget and visuals conflict, **not costing FPS wins**, see 6.7.
- Choppy, flickering or strobing animations.

## 3. Constraints

- Reading AMD CPU temperature, power and fan RPM requires a kernel driver. LibreHardwareMonitor now uses **PawnIO** (replaced WinRing0, which Windows Defender flags as vulnerable). **PawnIO must be installed separately.**
- FPS capture via PresentMon uses ETW and requires **administrator** rights.
- Therefore the app **runs elevated** (manifest `requireAdministrator`). "Launch with Windows" must use a **Task Scheduler** task with "run with highest privileges" (the `Run` registry key cannot start elevated apps silently).
- Some sensor values may read zero on some boards after the PawnIO transition: every metric must tolerate "unavailable".

## 4. Approaches considered

| | Approach | Trade-off |
|---|---|---|
| **Picked** | **.NET 10 (LTS) host + WebView2 UI + LibreHardwareMonitorLib + PresentMon** | One language for the backend, one `.exe`, sensors read in-process, UI built with web tech (exact match to the approved mockup). Windows only (acceptable). |
| Rejected | Tauri (Rust) + C# sensor sidecar | Two languages and two processes talking over IPC, because the good sensor library is .NET. More complexity, no benefit for the user. |
| Rejected | Native WPF/WinUI UI | Glow, needles and fluid animation are much harder and slower to iterate. |
| Rejected | Electron reading HWiNFO shared memory | Free HWiNFO shared memory stops every 12 h, and it depends on the software the user dislikes. |

Chosen by the user on the recommendation ("Opción 1").

## 5. Design decided with the user

### 5.1 Visual direction: Cockpit
Automotive/instrument-cluster look, dark background, neon glow. Reference: approved mockup.

- Fonts: Michroma (labels/display), Chakra Petch (numbers/UI), bundled locally (no network).
- Palette: background `#040609`; ice `#59e3ff` (neutral/idle); ok `#3dffa8`; warn `#ffb238`; hot `#ff3157`.
- UI copy in English (default; can be switched to Spanish later).

### 5.2 Cockpit view
- **Gaming layout** (game detected): GPU hero gauge in the center (temp arc + inner load arc, needle, peak marker; sub-line: load %, power W, clock MHz, hotspot °C). Left: CPU gauge (temp; load %, power W). Right: FPS gauge with 1% low.
- **Work layout** (no game): CPU becomes the hero (temp + load arc, clock), GPU moves to the left, RAM gauge replaces FPS on the right.
- **Idle**: gauges in ice color with state "IDLE" when load is negligible.
- **Bottom deck**: Cooling (CPU, GPU, case fans as spinning rotors with RPM; "ZERO RPM" when stopped), Memory (RAM and VRAM bars), CPU Threads (16 bars, one per logical processor).
- **Title bar**: brand, live dot, view tabs (COCKPIT / PERFORMANCE), mode label + detected process, session peak GPU/CPU temps, settings gear, window controls.

### 5.3 Performance view (Task Manager-style)
- Left list: CPU, GPU, Memory, Disk(s), Network adapter(s), each with a mini sparkline and current value.
- Right: selected device name + model, large 60-second history graph (grid, area fill, scan line), secondary dashed series where meaningful (temperature for CPU/GPU, write for disk, send for network), stats row below (6 values per device, as in the mockup).

### 5.4 Alerts
*(Builder calls in this section.)*
- **Full alert** (banner + red pulsing edge) only for **temperature** metrics (GPU temp, GPU hotspot, CPU temp) crossing "hot", and for **throttling**.
- **Throttling rule**: GPU (or CPU) clock drops ≥ 10% below its rolling 30 s max while load ≥ 90% and its temp/hotspot is in warn or hot, for ≥ 2 samples. Banner text: "GPU THERMAL THROTTLING · Clock 2589 → 2105 MHz · Hotspot 106°C". Otherwise the banner names the metric: "GPU HOTSPOT CRITICAL · 106°C".
- **FPS, RAM, VRAM** never raise a banner: they only change gauge/needle color.
- Clears automatically when back under the threshold (hysteresis, see 6.4).

### 5.5 Settings (drawer)
Display to open on, always on top, launch with Windows, auto-detect games, refresh rate, warn/hot thresholds for GPU temp, GPU hotspot, CPU temp, FPS (inverted: lower is worse).

Default thresholds: GPU temp 75/84 °C, GPU hotspot 95/105 °C, CPU temp 70/80 °C.

FPS color *(builder call)*: relative to the game's own pace, so a capped/vsync game is not permanently red. Warn when the **1% low** falls below 75% of the rolling 30 s average FPS (stutter), hot below 50%. When FPS is "--", no color state. The user can switch FPS to absolute thresholds in settings.

### 5.6 Animation rules (from mockup feedback)
- Value changes tween (~500 ms ease-out); never jump.
- Fan rotation runs on `requestAnimationFrame` with eased speed and a perceptual cap below the strobe range; motion-blur disc fades in at high RPM.
- No CSS `transform-origin` on SVG elements that also use the `transform` attribute (caused the rotor bug in the mockup).
- Respect `prefers-reduced-motion`.

## 6. Architecture (builder's latitude within these lines)

```
hw-monitor/
  src/
    Cockpit.Domain/        pure C#: metric snapshot model, threshold classification, hysteresis, mode decision, peaks
    Cockpit.Application/   use cases: sampling loop, history ring buffers, alert evaluation; ports (interfaces)
    Cockpit.Infrastructure/ adapters: LibreHardwareMonitor sensors, PresentMon FPS, game detection, settings store, startup task
    Cockpit.Host/          WPF window + WebView2, JS bridge, admin manifest, single-instance, tray icon
    ui/                    React + TypeScript + Vite, built to static files embedded in Host
  tests/
    Cockpit.Domain.Tests/ Cockpit.Application.Tests/   (xUnit)
    ui/ (Vitest)
```

Hexagonal: Domain and Application know nothing about LHM, PresentMon or WebView2. Ports: `ISensorSource`, `IFpsSource`, `IForegroundGameDetector`, `ISettingsStore`, `IStartupRegistrar`, `IUiSink`.

### 6.1 Data flow
1. Host starts the sampling loop (default 500 ms, configurable).
2. Each tick: `ISensorSource.Read()` → normalized `HardwareSnapshot` (nullable values for unavailable sensors); `IFpsSource.Current()` → FPS + 1% low for the tracked process (or null).
3. Application: updates peaks and history (60 s ring buffers per series), classifies each metric (ok/warn/hot/idle), decides mode (gaming/work/idle), evaluates alerts.
4. `IUiSink` sends one JSON message per tick to the UI via `CoreWebView2.PostWebMessageAsJson`. UI never polls.
5. UI → host messages: change settings, select view, window commands.

The UI renders; it does not compute classification or thresholds (single source of truth in Domain).

### 6.2 Sensors
LibreHardwareMonitorLib (NuGet) with CPU, GPU, Memory, Motherboard (Super I/O fans), Storage, Network enabled. Map sensors by type and name into the snapshot; unknown boards must degrade gracefully (missing fan → not shown).

### 6.3 FPS and game detection
- Bundle the PresentMon **console** build (pinned version, license-compatible), launched as a child process tracking the detected game process, CSV streamed via stdout. Compute FPS and 1% low over a rolling window in Application.
- Detection is two-stage *(builder call)* to keep idle cost low: (1) cheap pre-filter every 2 s: the foreground window is fullscreen or borderless-fullscreen on its monitor, **or** GPU 3D load ≥ 40%, and the process is not on an exclusion list (browsers, Explorer, the app itself, terminals, IDEs); (2) only then spawn PresentMon filtered to that process. It counts as a game once PresentMon sees it presenting frames. PresentMon is stopped when the process exits or loses the pre-filter for 10 s.
- User can force-include/exclude a process later (v2).
- If PresentMon fails or is unavailable: FPS shows "--", gaming layout still activates from GPU load + foreground fullscreen heuristic.

### 6.3b Work and idle modes *(builder call)*
- **Idle**: CPU < 10% and GPU < 10% for 10 s.
- **Work**: no game and not idle. The mode tag lists running dev-tool processes matched by name (claude, node, dotnet, code, git, python, cargo), top 3 by CPU; falls back to "no game" when none match.

### 6.4 Alert hysteresis
A metric enters "hot" at its threshold and leaves only when 3 °C (or 5 FPS) below it, and must stay above for ≥ 2 consecutive samples to trigger. Prevents flicker at the boundary.

### 6.5 First run and driver
On start, detect PawnIO. If missing: show a one-screen explanation with a button that opens the official PawnIO download page; the app keeps running with the sensors that work without it (GPU via AMD driver, load, RAM, disk, network). Never bundle or silently install a kernel driver.

### 6.5b Performance-view stat sources *(builder call)*
Stats not provided by LibreHardwareMonitor come from Windows: memory committed/cached and disk response time from performance counters; RAM speed/slots and network link speed/adapter name from WMI/`NetworkInterface`. **No ping**: the app makes no outbound network traffic; that stat is replaced by "Adapter". Any stat that is unavailable on the machine is hidden, not shown as zero.

### 6.6 Window
Remembers monitor, position and size; borderless with custom title bar; always-on-top optional; minimizes to tray; single instance.

### 6.7 Render budget *(builder call)*
- UI animations capped at 30 fps while a game is detected, 60 fps otherwise.
- Rendering and rAF loops pause when the window is minimized, in tray, or fully occluded; sampling continues at 2 s for alerts and peaks.
- Glow (`drop-shadow`) is the first thing reduced if measurements exceed the budget.
- Measure on the target machine: FPS with and without Cockpit open in one GPU-bound game; the difference must be within run-to-run noise.

## 7. Testing
- Domain/Application: unit tests (xUnit) for classification, hysteresis, mode decision, peaks, ring buffers, FPS/1% low math, with fake ports.
- Sensor/PresentMon adapters: thin, tested against recorded fixture data (captured CSV/snapshots), plus a manual smoke check on the target machine.
- UI: Vitest for message-to-view-model mapping; visual check against the mockup.

## 8. Left to the builder
- Exact LHM sensor-name mapping for this board, PresentMon version pin and CLI flags (confirm with `--help`), the JSON message schema, component breakdown in React, tray menu contents, packaging (single-file publish vs. installer).

## 9. Open for the user
- (none at the moment)
