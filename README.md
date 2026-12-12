# Cockpit

A hardware monitor for a second screen that shows only what matters: temperatures, load, power, clocks, fans and FPS as an instrument cluster, plus a Task Manager–style performance view. It switches layout on its own between **gaming**, **work** and **idle**, and raises a banner only for real problems (critical temperatures and thermal throttling).

## Requirements

- Windows 10/11 x64
- [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)
- Microsoft Edge WebView2 Runtime (included with Windows 11)
- Administrator rights (the app asks on start; sensors and FPS capture need them)
- [PawnIO](https://pawnio.eu/) driver for CPU temperature, CPU power and motherboard fans. Without it, everything else works and the app shows a notice. Cockpit never installs it for you.
- FPS uses the bundled PresentMon 2.6.1 console build (`src/Cockpit.Host/tools/PresentMon.exe`, Intel, MIT). If it is blocked or missing, FPS shows `--`.

## Build

```powershell
cd ui
npm ci
npm run build
cd ..
dotnet publish src/Cockpit.Host -c Release -o publish
```

Run `publish\Cockpit.Host.exe`.

## Develop

```powershell
dotnet test                       # domain, application and infrastructure tests
cd ui; npm test                   # UI tests
cd ui; npm run dev                # UI at http://localhost:5173/?demo=gaming (also: work, alarm, idle; add &nodriver)
```

A Debug build of the host loads the Vite dev server when `ui/dist` is missing, or any URL set in `COCKPIT_DEV_URL`.

## How it behaves

- **Modes:** gaming when a fullscreen or GPU-heavy app is in front (GPU in the center, FPS on the right); work otherwise (CPU in the center, RAM on the right); idle after 10 s with CPU and GPU under 10%.
- **Colors:** green nominal, amber elevated, red critical, cyan idle. Default limits: GPU 75/84 °C, hotspot 95/105 °C, CPU 70/80 °C. FPS is relative by default (1% low under 75% of average is amber, under 50% red); an absolute mode is in settings.
- **Missing data** shows `--` or is hidden, never `0`.
- Sampling slows to every 2 s while the window is minimized or hidden; animations run at 30 fps while gaming.
- Settings live in `%LOCALAPPDATA%\Cockpit\settings.json`. "Launch with Windows" creates a scheduled task named `Cockpit` (run with highest privileges).
- The app makes no network requests.

## Known limitations

- Windows only. No fan or power control, no in-game overlay.
- Motherboard fan names depend on the board's Super I/O chip; labels are mapped to CPU / PUMP / CASE by name.
- Disk response time is shown only on single-disk systems.
