import type { Settings, UiFrame } from "../types";
import { clamp01, fmt, isNum, tempPct } from "../format";
import { Gauge, type GaugeProps } from "./Gauge";
import { layoutFor, type GaugeKind } from "./layout";
import { Deck } from "./Deck";

const FPS_SCALE = 165;

function gaugeFor(kind: GaugeKind, frame: UiFrame, settings: Settings | null, hero: boolean): GaugeProps {
  const m = frame.metrics;
  const v = (k: keyof UiFrame["metrics"]) => m[k]?.value ?? null;
  const st = (k: keyof UiFrame["metrics"]) => m[k]?.state ?? "unknown";

  switch (kind) {
    case "gpu":
      return {
        label: "GPU",
        value: v("gpuTemp"),
        unit: "°C",
        pct: tempPct(v("gpuTemp")),
        state: st("gpuTemp"),
        inner: hero ? (isNum(v("gpuLoad")) ? v("gpuLoad")! / 100 : null) : undefined,
        peak: tempPct(frame.peaks.gpuTemp),
        redFrom: tempPct(settings?.thresholds.gpuTemp.hot ?? 84) ?? 0,
        sub: (
          <>
            <span><b>{fmt(v("gpuLoad"))}%</b></span>
            <span><b>{fmt(v("gpuPower"))}</b> W</span>
            {hero && <span><b>{fmt(v("gpuClock"))}</b> MHz</span>}
            {hero && isNum(v("gpuHotspot")) && <span>HS <b>{fmt(v("gpuHotspot"))}°</b></span>}
          </>
        ),
      };
    case "cpu":
      return {
        label: "CPU",
        value: v("cpuTemp"),
        unit: "°C",
        pct: tempPct(v("cpuTemp")) ?? (isNum(v("cpuLoad")) ? clamp01(v("cpuLoad")! / 100) : null),
        state: isNum(v("cpuTemp")) ? st("cpuTemp") : st("cpuLoad"),
        inner: hero ? (isNum(v("cpuLoad")) ? v("cpuLoad")! / 100 : null) : undefined,
        peak: tempPct(frame.peaks.cpuTemp),
        redFrom: tempPct(settings?.thresholds.cpuTemp.hot ?? 80) ?? 0,
        sub: (
          <>
            <span><b>{fmt(v("cpuLoad"))}%</b> load</span>
            {isNum(v("cpuPower")) && <span><b>{fmt(v("cpuPower"))}</b> W</span>}
            {hero && isNum(v("cpuClock")) && <span><b>{fmt(v("cpuClock"))}</b> MHz</span>}
          </>
        ),
      };
    case "fps":
      return {
        label: "FPS",
        value: v("fps"),
        unit: "",
        pct: isNum(v("fps")) ? clamp01(v("fps")! / FPS_SCALE) : null,
        state: st("fps"),
        sub: <span>1% low <b>{fmt(v("fpsLow"))}</b></span>,
      };
    case "ram": {
      const total = frame.details.memory.totalGb;
      const used = v("ram");
      return {
        label: "RAM",
        value: used,
        unit: "GB",
        digits: 1,
        pct: isNum(used) && isNum(total) && total > 0 ? clamp01(used / total) : null,
        state: st("ram"),
        redFrom: 0.9,
        sub: <span>of <b>{fmt(total)}</b> GB</span>,
      };
    }
  }
}

export function CockpitView({ frame, settings }: { frame: UiFrame; settings: Settings | null }) {
  const layout = layoutFor(frame.mode);
  return (
    <>
      <div className="cluster" key={frame.mode}>
        <Gauge {...gaugeFor(layout.left, frame, settings, false)} />
        <Gauge {...gaugeFor(layout.center, frame, settings, true)} hero />
        <Gauge {...gaugeFor(layout.right, frame, settings, false)} />
      </div>
      <Deck frame={frame} />
    </>
  );
}
