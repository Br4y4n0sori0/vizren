import type { UiFrame } from "../types";
import { fmt, isNum } from "../format";
import { stateClass, type GaugeClass } from "../cockpit/Gauge";

export interface DeviceEntry {
  id: string;
  name: string;
  /** History key of the main series (solid line + area). */
  primary: string;
  /** History key of the dashed series, if any. */
  secondary?: string;
  /** Scale label above the chart. */
  scale: string;
  legend: string[];
  /** Fixed max of the primary series; null = auto-scale. */
  fixedMax: number | null;
  /** Fixed max of the secondary series; undefined = share the primary's. */
  secondaryMax?: number;
  unit: string;
  /** Floor for the auto-scale max. */
  floor: number;
}

export interface Stat {
  key: string;
  value: string;
  unit?: string;
  highlight?: boolean;
}

const hasAny = (values: (number | null | undefined)[]) => values.some(isNum);
const series = (f: UiFrame, k: string) => f.history[k] ?? [];
const latest = (f: UiFrame, k: string): number | null => {
  const s = series(f, k);
  for (let i = s.length - 1; i >= 0; i--) if (isNum(s[i])) return s[i];
  return null;
};

export function devicesFrom(frame: UiFrame): DeviceEntry[] {
  const d = frame.details;
  const out: DeviceEntry[] = [
    { id: "cpu", name: "CPU", primary: "cpu", secondary: "cpuTemp", scale: "% Utilization · 60 seconds", legend: ["Utilization", "Temperature °C"], fixedMax: 100, secondaryMax: 100, unit: "%", floor: 100 },
  ];
  if (hasAny([d.gpu.tempC, d.gpu.loadPct, d.gpu.powerW, ...series(frame, "gpu")]))
    out.push({ id: "gpu", name: "GPU", primary: "gpu", secondary: "gpuTemp", scale: "% 3D utilization · 60 seconds", legend: ["3D", "Temperature °C"], fixedMax: 100, secondaryMax: 100, unit: "%", floor: 100 });
  if (isNum(d.memory.usedGb))
    out.push({ id: "memory", name: "Memory", primary: "ram", scale: `Memory usage · ${fmt(d.memory.totalGb)} GB`, legend: ["In use"], fixedMax: d.memory.totalGb ?? null, unit: "GB", floor: 1 });
  for (const disk of d.disks) {
    if (!hasAny([disk.readMBs, disk.writeMBs, disk.activePct, disk.tempC])) continue;
    out.push({ id: `disk:${disk.name}`, name: disk.name, primary: `disk:${disk.name}:read`, secondary: `disk:${disk.name}:write`, scale: "Transfer rate · MB/s", legend: ["Read", "Write"], fixedMax: null, unit: "MB/s", floor: 50 });
  }
  for (const net of d.networks) {
    out.push({ id: `net:${net.name}`, name: net.name, primary: `net:${net.name}:recv`, secondary: `net:${net.name}:send`, scale: "Throughput · Mbps", legend: ["Receive", "Send"], fixedMax: null, unit: "Mbps", floor: 5 });
  }
  return out;
}

/** Auto-scale: 1.15 × the max of the visible series, never below the floor. */
export function autoMax(visible: (number | null)[][], floor: number): number {
  let max = 0;
  for (const s of visible) for (const v of s) if (isNum(v) && v > max) max = v;
  return Math.max(floor, max * 1.15);
}

export function maxFor(dev: DeviceEntry, frame: UiFrame): number {
  if (dev.fixedMax !== null) return dev.fixedMax;
  const visible = [series(frame, dev.primary)];
  if (dev.secondary) visible.push(series(frame, dev.secondary));
  return autoMax(visible, dev.floor);
}

export function colorFor(dev: DeviceEntry, frame: UiFrame): GaugeClass {
  const m = frame.metrics;
  if (dev.id === "cpu") return stateClass(m.cpuTemp?.value != null ? m.cpuTemp.state : (m.cpuLoad?.state ?? "unknown"));
  if (dev.id === "gpu") return stateClass(m.gpuTemp?.state ?? "unknown");
  if (dev.id === "memory") return stateClass(m.ram?.state ?? "unknown");
  return "cool";
}

const mbs = (v: number | null) => (isNum(v) ? (v >= 100 ? fmt(v) : fmt(v, 1)) : "--");

/** One-line summary under the device name in the sidebar. */
export function miniFor(dev: DeviceEntry, frame: UiFrame): { main: string; rest: string } {
  const d = frame.details;
  if (dev.id === "cpu") return { main: `${fmt(latest(frame, "cpu"))}%`, rest: isNum(d.cpu.tempC) ? ` · ${fmt(d.cpu.tempC)}°C` : "" };
  if (dev.id === "gpu") return { main: `${fmt(latest(frame, "gpu"))}%`, rest: isNum(d.gpu.tempC) ? ` · ${fmt(d.gpu.tempC)}°C` : "" };
  if (dev.id === "memory") {
    const pct = isNum(d.memory.usedGb) && isNum(d.memory.totalGb) ? ` (${fmt((d.memory.usedGb / d.memory.totalGb) * 100)}%)` : "";
    return { main: fmt(d.memory.usedGb, 1), rest: ` / ${fmt(d.memory.totalGb)} GB${pct}` };
  }
  if (dev.id.startsWith("disk:")) return { main: `R ${mbs(latest(frame, dev.primary))}`, rest: ` · W ${mbs(latest(frame, dev.secondary!))} MB/s` };
  return { main: `↓ ${fmt(latest(frame, dev.primary), 1)}`, rest: ` · ↑ ${fmt(latest(frame, dev.secondary!), 1)} Mbps` };
}

/** Stats row. Any stat whose value is unavailable is omitted (never shown as 0). */
export function statsFor(dev: DeviceEntry, frame: UiFrame): Stat[] {
  const d = frame.details;
  const s = (key: string, v: number | null | undefined, unit: string, digits = 0, highlight = false): Stat | null =>
    isNum(v) ? { key, value: fmt(v, digits), unit, highlight } : null;
  let list: (Stat | null)[];

  if (dev.id === "cpu") {
    const threads = d.cpu.threadLoadPct.length;
    list = [
      s("UTILIZATION", d.cpu.loadPct, "%"),
      s("SPEED", isNum(d.cpu.clockMhz) ? d.cpu.clockMhz / 1000 : null, "GHz", 2),
      s("TEMP", d.cpu.tempC, "°C", 0, true),
      s("POWER", d.cpu.powerW, "W"),
      threads > 0 ? { key: "THREADS", value: String(threads) } : null,
    ];
  } else if (dev.id === "gpu") {
    list = [
      s("UTILIZATION", d.gpu.loadPct, "%"),
      s("CLOCK", d.gpu.clockMhz, "MHz"),
      s("TEMP", d.gpu.tempC, "°C", 0, true),
      s("HOTSPOT", d.gpu.hotspotC, "°C"),
      s("POWER", d.gpu.powerW, "W"),
      isNum(d.gpu.vramUsedGb) ? { key: "VRAM", value: fmt(d.gpu.vramUsedGb, 1), unit: isNum(d.gpu.vramTotalGb) ? `/ ${fmt(d.gpu.vramTotalGb)} GB` : "GB" } : null,
    ];
  } else if (dev.id === "memory") {
    const m = d.memory;
    list = [
      s("IN USE", m.usedGb, "GB", 1, true),
      s("AVAILABLE", isNum(m.usedGb) && isNum(m.totalGb) ? m.totalGb - m.usedGb : null, "GB", 1),
      isNum(m.committedGb) ? { key: "COMMITTED", value: fmt(m.committedGb), unit: isNum(m.commitLimitGb) ? `/ ${fmt(m.commitLimitGb)} GB` : "GB" } : null,
      s("CACHED", m.cachedGb, "GB", 1),
      s("SPEED", m.speedMts, "MT/s"),
    ];
  } else if (dev.id.startsWith("disk:")) {
    const disk = d.disks.find((x) => `disk:${x.name}` === dev.id);
    list = disk
      ? [
          isNum(disk.readMBs) ? { key: "READ", value: mbs(disk.readMBs), unit: "MB/s", highlight: true } : null,
          isNum(disk.writeMBs) ? { key: "WRITE", value: mbs(disk.writeMBs), unit: "MB/s" } : null,
          s("ACTIVE", disk.activePct, "%"),
          s("RESPONSE", disk.responseMs, "ms", 1),
          s("TEMP", disk.tempC, "°C"),
        ]
      : [];
  } else {
    const net = d.networks.find((x) => `net:${x.name}` === dev.id);
    list = net
      ? [
          { key: "RECEIVE", value: fmt(net.recvMbps, 1), unit: "Mbps", highlight: true },
          { key: "SEND", value: fmt(net.sendMbps, 1), unit: "Mbps" },
          s("LINK", net.linkGbps, "Gbps", net.linkGbps !== null && net.linkGbps < 1 ? 2 : 1),
          { key: "ADAPTER", value: net.name },
        ]
      : [];
  }
  return list.filter((x): x is Stat => x !== null);
}
