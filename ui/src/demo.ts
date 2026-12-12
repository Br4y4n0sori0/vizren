// Fake frame generator for visual checks in a plain browser: ?demo=gaming|work|alarm|idle
// Only loaded when __DEMO__ is true (dev builds); stripped from the production bundle.
import { dispatch } from "./store";
import type { MetricState, MetricView, Mode, UiFrame } from "./types";

type Scenario = "gaming" | "work" | "alarm" | "idle";

const HISTORY = 120;
const history: Record<string, (number | null)[]> = {};
const push = (k: string, v: number | null) => {
  const a = (history[k] ??= Array(HISTORY).fill(null));
  a.push(v);
  if (a.length > HISTORY) a.shift();
};

const band = (v: number, warn: number, hot: number, lower = false): MetricState =>
  lower ? (v < hot ? "hot" : v < warn ? "warn" : "ok") : v >= hot ? "hot" : v >= warn ? "warn" : "ok";
const mv = (value: number | null, state: MetricState): MetricView => ({ value, state });

let t = 0;
let peakG = 0;
let peakC = 0;

function sample(s: Scenario) {
  t++;
  const n = () => Math.random() - 0.5;
  if (s === "gaming") {
    const L = 0.72 + 0.14 * Math.sin(t / 7) + n() * 0.05;
    return { L, gpuT: 64 + L * 14, hot: 76 + L * 18, gpuLoad: 82 + L * 15, pwr: 110 + L * 45, clk: 2500 + n() * 60, fps: 118 - L * 30 + n() * 8, low: 86 - L * 25,
      cpuT: 58 + L * 10, cpuLoad: 38 + L * 18, ram: 17 + L * 2, vram: 6.2 + L * 1.2, cores: 0.35 + L * 0.2, fanC: 1150 + L * 300, fanG: 1700 + L * 500, fanK: 900 };
  }
  if (s === "work") {
    const L = (Math.sin(t / 5) > 0.2 ? 0.85 : 0.2) + n() * 0.1;
    return { L, gpuT: 41 + n() * 2, hot: 50, gpuLoad: 6 + n() * 4, pwr: 18, clk: 500, fps: null, low: null,
      cpuT: 48 + L * 30, cpuLoad: 10 + L * 80, ram: 22 + L * 9, vram: 1.1, cores: L, fanC: 900 + L * 900, fanG: 0, fanK: 800 + L * 200 };
  }
  if (s === "alarm") {
    const L = 0.95 + n() * 0.04;
    return { L, gpuT: 87 + n() * 2, hot: 104 + n() * 3, gpuLoad: 99, pwr: 158 + n() * 6, clk: 2105 + n() * 40, fps: 54 + n() * 8, low: 31,
      cpuT: 72 + n() * 3, cpuLoad: 55, ram: 19, vram: 7.6, cores: 0.55, fanC: 1600, fanG: 2900, fanK: 1100 };
  }
  return { L: 0.05, gpuT: 38 + n(), hot: 45, gpuLoad: 1, pwr: 9, clk: 0, fps: null, low: null,
    cpuT: 41 + n() * 2, cpuLoad: 3 + Math.abs(n()) * 5, ram: 11.8, vram: 0.6, cores: 0.04, fanC: 650, fanG: 0, fanK: 620 };
}

function frame(s: Scenario): UiFrame {
  const x = sample(s);
  const mode: Mode = s === "alarm" ? "gaming" : s;
  peakG = Math.max(peakG, x.gpuT);
  peakC = Math.max(peakC, x.cpuT);
  const disk = s === "work" ? x.L * 900 : s === "idle" ? 2 : 40 + Math.random() * 60;
  const net = mode === "gaming" ? 8 + Math.random() * 6 : s === "work" ? 2 + Math.random() * 30 : 0.3;
  const dr = disk * (0.6 + Math.random() * 0.4);
  const dw = disk * 0.35 * Math.random();
  const threads = Array.from({ length: 16 }, (_, i) =>
    100 * Math.max(0.04, Math.min(1, x.cores + (Math.random() - 0.5) * 0.5 * (x.cores + 0.2) + (i % 2 ? -0.05 : 0.05))));

  push("cpu", x.cpuLoad); push("cpuTemp", x.cpuT); push("gpu", x.gpuLoad); push("gpuTemp", x.gpuT); push("ram", x.ram);
  push("disk:Samsung SSD 980 1TB:read", dr); push("disk:Samsung SSD 980 1TB:write", dw);
  push("net:Ethernet 2:recv", net); push("net:Ethernet 2:send", net * 0.15);

  const gpuIdle = x.gpuLoad < 10;
  const fpsState: MetricState = x.fps === null ? "unknown" : x.low! < x.fps * 0.5 ? "hot" : x.low! < x.fps * 0.75 ? "warn" : band(x.fps, 90, 60, true);

  return {
    mode,
    modeTag: mode === "gaming" ? "Cyberpunk2077.exe" : s === "work" ? "claude · node · dotnet" : "no game",
    driverAvailable: !new URLSearchParams(location.search).has("nodriver"),
    metrics: {
      gpuTemp: mv(x.gpuT, gpuIdle && s !== "alarm" ? "idle" : band(x.gpuT, 75, 84)),
      gpuHotspot: mv(x.hot, band(x.hot, 95, 105)),
      gpuLoad: mv(x.gpuLoad, "ok"),
      gpuPower: mv(x.pwr, "ok"),
      gpuClock: mv(x.clk || null, "ok"),
      cpuTemp: mv(x.cpuT, s === "idle" ? "idle" : band(x.cpuT, 70, 80)),
      cpuLoad: mv(x.cpuLoad, "ok"),
      cpuPower: mv(30 + x.cpuLoad * 0.9, "ok"),
      cpuClock: mv(3800 + x.L * 900, "ok"),
      fps: mv(x.fps, fpsState),
      fpsLow: mv(x.low, fpsState),
      ram: mv(x.ram, band(x.ram / 47.9, 0.75, 0.9)),
      vram: mv(x.vram, band(x.vram / 8, 0.75, 0.9)),
    },
    fans: [
      { label: "CPU", rpm: x.fanC },
      { label: "GPU", rpm: x.fanG },
      { label: "CASE", rpm: x.fanK },
    ],
    threads,
    peaks: { gpuTemp: peakG, cpuTemp: peakC },
    alert: s === "alarm" ? { title: "GPU THERMAL THROTTLING", detail: `Clock 2589 → ${Math.round(x.clk)} MHz · Hotspot ${Math.round(x.hot)}°C` } : null,
    history: Object.fromEntries(Object.entries(history).map(([k, v]) => [k, [...v]])),
    details: {
      cpu: { tempC: x.cpuT, loadPct: x.cpuLoad, powerW: 30 + x.cpuLoad * 0.9, clockMhz: 3800 + x.L * 900, threadLoadPct: threads },
      gpu: { tempC: x.gpuT, hotspotC: x.hot, loadPct: x.gpuLoad, powerW: x.pwr, clockMhz: x.clk || null, vramUsedGb: x.vram, vramTotalGb: 8 },
      memory: { usedGb: x.ram, totalGb: 47.9, committedGb: x.ram * 1.3, commitLimitGb: 55, cachedGb: 14 - x.L * 3, speedMts: 3200 },
      disks: [{ name: "Samsung SSD 980 1TB", readMBs: dr, writeMBs: dw, activePct: Math.min(100, dr / 9), responseMs: 0.4, tempC: 44 }],
      networks: [{ name: "Ethernet 2", recvMbps: net, sendMbps: net * 0.15, linkGbps: 2.5 }],
    },
  };
}

export function startDemo(param: string | null): void {
  const s: Scenario = param === "work" || param === "alarm" || param === "idle" ? param : "gaming";
  dispatch({ type: "monitors", data: [{ deviceName: "\\\\.\\DISPLAY1", label: "Monitor 1 · 2560×1440 (primary)" }, { deviceName: "\\\\.\\DISPLAY2", label: "Monitor 2 · 1920×1080" }] });
  dispatch({ type: "settings", data: {
    monitorDeviceName: "\\\\.\\DISPLAY2", alwaysOnTop: true, launchWithWindows: false, autoDetectGames: true, refreshMs: 500,
    thresholds: { gpuTemp: { warn: 75, hot: 84, exitMargin: 3, lowerIsWorse: false }, gpuHotspot: { warn: 95, hot: 105, exitMargin: 3, lowerIsWorse: false }, cpuTemp: { warn: 70, hot: 80, exitMargin: 3, lowerIsWorse: false } },
    fpsAbsolute: false, fpsWarn: 90, fpsHot: 60, placement: null,
  } });
  for (let i = 0; i < HISTORY; i++) frame(s);
  dispatch({ type: "frame", data: frame(s) });
  setInterval(() => dispatch({ type: "frame", data: frame(s) }), 500);
}
