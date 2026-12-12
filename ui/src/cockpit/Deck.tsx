import type { MetricView, UiFrame } from "../types";
import { clamp01, fmt, isNum } from "../format";
import { stateClass } from "./Gauge";
import { Fans } from "./Fan";

function Bar({ label, metric, total }: { label: string; metric?: MetricView; total: number | null }) {
  const used = metric?.value ?? null;
  const pct = isNum(used) && isNum(total) && total > 0 ? clamp01(used / total) : 0;
  return (
    <div className={`bar ${stateClass(metric?.state ?? "unknown")}`}>
      <div className="row">
        <span>{label}</span>
        <b>{isNum(used) ? `${fmt(used, 1)} / ${fmt(total, 0)} GB` : "--"}</b>
      </div>
      <div className="tube">
        <div className="fill" style={{ width: `${pct * 100}%` }} />
      </div>
    </div>
  );
}

const threadClass = (v: number) => (v > 85 ? "hot" : v > 60 ? "warn" : "ok");

export function Deck({ frame }: { frame: UiFrame }) {
  const threads = frame.threads;
  return (
    <div className="deck">
      <div className="bay">
        <h4>COOLING</h4>
        <Fans fans={frame.fans} />
      </div>
      <div className="bay">
        <h4>MEMORY</h4>
        <Bar label="RAM" metric={frame.metrics.ram} total={frame.details.memory.totalGb} />
        <Bar label="VRAM" metric={frame.metrics.vram} total={frame.details.gpu.vramTotalGb} />
      </div>
      <div className="bay">
        <h4>CPU THREADS</h4>
        <div className="coresWrap">
          <div className="cores" style={{ gridTemplateColumns: `repeat(${Math.max(1, threads.length)}, 1fr)` }}>
            {threads.map((t, i) => {
              const v = isNum(t) ? Math.max(4, Math.min(100, t)) : 4;
              return <div key={i} className={`core ${isNum(t) ? threadClass(t) : "cool"}`} style={{ height: `${v}%` }} />;
            })}
          </div>
          {threads.length > 0 && (
            <div className="coreAxis">
              <span>T0</span>
              <span>T{threads.length - 1}</span>
            </div>
          )}
        </div>
      </div>
    </div>
  );
}
