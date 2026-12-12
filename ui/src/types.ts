// Mirror of Cockpit.Application.UiFrame / Settings (JSON camelCase).

export type MetricState = "unknown" | "idle" | "ok" | "warn" | "hot";
export type Mode = "gaming" | "work" | "idle";

export interface MetricView {
  value: number | null;
  state: MetricState;
}

export interface FanView {
  label: string;
  rpm: number | null;
}

export interface AlertView {
  title: string;
  detail: string;
}

export interface CpuReading {
  tempC: number | null;
  loadPct: number | null;
  powerW: number | null;
  clockMhz: number | null;
  threadLoadPct: (number | null)[];
}

export interface GpuReading {
  tempC: number | null;
  hotspotC: number | null;
  loadPct: number | null;
  powerW: number | null;
  clockMhz: number | null;
  vramUsedGb: number | null;
  vramTotalGb: number | null;
}

export interface MemoryReading {
  usedGb: number | null;
  totalGb: number | null;
  committedGb: number | null;
  commitLimitGb: number | null;
  cachedGb: number | null;
  speedMts: number | null;
}

export interface DiskReading {
  name: string;
  readMBs: number | null;
  writeMBs: number | null;
  activePct: number | null;
  responseMs: number | null;
  tempC: number | null;
}

export interface NetReading {
  name: string;
  recvMbps: number | null;
  sendMbps: number | null;
  linkGbps: number | null;
}

export interface PerfDetails {
  cpu: CpuReading;
  gpu: GpuReading;
  memory: MemoryReading;
  disks: DiskReading[];
  networks: NetReading[];
}

export type MetricKey =
  | "gpuTemp" | "gpuHotspot" | "gpuLoad" | "gpuPower" | "gpuClock"
  | "cpuTemp" | "cpuLoad" | "cpuPower" | "cpuClock"
  | "fps" | "fpsLow" | "ram" | "vram";

export interface UiFrame {
  mode: Mode;
  modeTag: string | null;
  driverAvailable: boolean;
  metrics: Partial<Record<MetricKey, MetricView>>;
  fans: FanView[];
  threads: (number | null)[];
  peaks: Record<string, number | null>;
  alert: AlertView | null;
  history: Record<string, (number | null)[]>;
  details: PerfDetails;
}

export interface ThresholdBand {
  warn: number;
  hot: number;
  exitMargin: number;
  lowerIsWorse: boolean;
}

export interface Settings {
  monitorDeviceName: string | null;
  alwaysOnTop: boolean;
  launchWithWindows: boolean;
  autoDetectGames: boolean;
  refreshMs: number;
  thresholds: { gpuTemp: ThresholdBand; gpuHotspot: ThresholdBand; cpuTemp: ThresholdBand };
  fpsAbsolute: boolean;
  fpsWarn: number;
  fpsHot: number;
  placement: { left: number; top: number; width: number; height: number } | null;
}

export interface MonitorInfo {
  deviceName: string;
  label: string;
}

export type HostMessage =
  | { type: "frame"; data: UiFrame }
  | { type: "settings"; data: Settings }
  | { type: "monitors"; data: MonitorInfo[] }
  | { type: "visibility"; data: { hidden: boolean } };

export type UiMessage =
  | { type: "ready" }
  | { type: "saveSettings"; data: Settings }
  | { type: "window"; data: "drag" | "minimize" | "maximize" | "close" }
  | { type: "openPawnIoPage" };
