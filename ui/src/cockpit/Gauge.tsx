import { memo, type ReactNode } from "react";
import type { MetricState } from "../types";
import { clamp01, isNum } from "../format";

const C = 2 * Math.PI * 84;
const SWEEP = C * 0.75;
const C2 = 2 * Math.PI * 70;
const SWEEP2 = C2 * 0.75;

export type GaugeClass = "ok" | "warn" | "hot" | "cool";

export const stateClass = (s: MetricState): GaugeClass => (s === "ok" || s === "warn" || s === "hot" ? s : "cool");

const WORD: Record<GaugeClass, string> = { ok: "NOMINAL", warn: "ELEVATED", hot: "CRITICAL", cool: "IDLE" };

export interface GaugeProps {
  label: string;
  value: number | null;
  unit: string;
  /** Needle position 0–1; null hides the arc and needle. */
  pct: number | null;
  state: MetricState;
  sub?: ReactNode;
  /** Inner ring 0–1 (load). */
  inner?: number | null;
  /** Peak marker 0–1. */
  peak?: number | null;
  /** Red tick zone starts at this fraction (0 = none). */
  redFrom?: number;
  hero?: boolean;
  digits?: number;
}

const Ticks = memo(function Ticks({ redFrom }: { redFrom: number }) {
  const lines = [];
  for (let i = 0; i <= 40; i++) {
    const a = ((135 + (i * 270) / 40) * Math.PI) / 180;
    const maj = i % 5 === 0;
    const r1 = 95;
    const r2 = maj ? 88 : 91;
    const red = redFrom > 0 && i / 40 >= redFrom;
    lines.push(
      <line
        key={i}
        className={`tick${maj ? " maj" : ""}${red ? " red" : ""}`}
        strokeWidth={maj ? 1.6 : 1}
        x1={100 + r1 * Math.cos(a)}
        y1={100 + r1 * Math.sin(a)}
        x2={100 + r2 * Math.cos(a)}
        y2={100 + r2 * Math.sin(a)}
      />,
    );
  }
  return <>{lines}</>;
});

export function Gauge({ label, value, unit, pct, state, sub, inner, peak, redFrom = 0, hero = false, digits = 0 }: GaugeProps) {
  const cls = stateClass(state);
  const p = isNum(pct) ? clamp01(pct) : 0;
  const shown = isNum(pct);
  const pk = isNum(peak) ? clamp01(peak) : null;
  const pkA = pk === null ? 0 : ((135 + pk * 270) * Math.PI) / 180;
  const width = hero ? 7 : 8;

  return (
    <div className={`g ${hero ? "hero" : "side"} ${cls}`}>
      <svg viewBox="0 0 200 200" aria-hidden="true">
        <Ticks redFrom={redFrom} />
        <circle className="trk" cx="100" cy="100" r="84" strokeWidth={width} strokeDasharray={`${SWEEP} ${C}`} transform="rotate(135 100 100)" />
        <circle className="arc" cx="100" cy="100" r="84" strokeWidth={width} strokeDasharray={`${SWEEP * p} ${C}`} transform="rotate(135 100 100)" />
        {inner !== undefined && (
          <>
            <circle className="trk" cx="100" cy="100" r="70" strokeWidth="2.5" strokeDasharray={`${SWEEP2} ${C2}`} transform="rotate(135 100 100)" />
            <circle className="arc2" cx="100" cy="100" r="70" strokeWidth="2.5" strokeDasharray={`${SWEEP2 * (isNum(inner) ? clamp01(inner) : 0)} ${C2}`} transform="rotate(135 100 100)" />
          </>
        )}
        {pk !== null && <circle className="peak" r="2.2" cx={100 + 77 * Math.cos(pkA)} cy={100 + 77 * Math.sin(pkA)} />}
        {shown && (
          <g className="needle" style={{ transform: `rotate(${135 + p * 270}deg)` }}>
            <line x1={hero ? 150 : 148} y1="100" x2={hero ? 183 : 182} y2="100" strokeWidth={hero ? 2.4 : 2.8} />
          </g>
        )}
      </svg>
      <div className="face">
        <div className="name">{label}</div>
        <div className="num" data-testid="gauge-num">
          {isNum(value) ? value.toFixed(digits) : "--"}
          {isNum(value) && unit && <span className="unit">{unit}</span>}
        </div>
        {sub && <div className="sub">{sub}</div>}
        <div className="state">{isNum(value) ? WORD[cls] : "NO DATA"}</div>
      </div>
    </div>
  );
}
