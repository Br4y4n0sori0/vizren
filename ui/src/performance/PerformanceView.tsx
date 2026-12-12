import { useState } from "react";
import type { UiFrame } from "../types";
import { fmt } from "../format";
import { HistoryChart } from "./HistoryChart";
import { colorFor, devicesFrom, maxFor, miniFor, statsFor, type DeviceEntry } from "./devices";

function DeviceList({ frame, devices, selected, onSelect }: { frame: UiFrame; devices: DeviceEntry[]; selected: string; onSelect: (id: string) => void }) {
  return (
    <nav className="side-list">
      {devices.map((d) => {
        const mini = miniFor(d, frame);
        const prim = frame.history[d.primary] ?? [];
        return (
          <button key={d.id} className={`dev ${colorFor(d, frame)}${d.id === selected ? " on" : ""}`} onClick={() => onSelect(d.id)}>
            <div className="mini">
              <HistoryChart primary={prim} max={maxFor(d, frame)} width={100} height={40} slots={prim.length} />
            </div>
            <div>
              <div className="t1">{d.name}</div>
              <div className="t2"><b>{mini.main}</b>{mini.rest}</div>
            </div>
          </button>
        );
      })}
    </nav>
  );
}

function StatsRow({ dev, frame }: { dev: DeviceEntry; frame: UiFrame }) {
  return (
    <div className="stats">
      {statsFor(dev, frame).map((s) => (
        <div className="stat" key={s.key}>
          <div className="k">{s.key}</div>
          <div className={`v${s.highlight ? " c" : ""}`}>
            {s.value}
            {s.unit && <small>{s.unit}</small>}
          </div>
        </div>
      ))}
    </div>
  );
}

export function PerformanceView({ frame }: { frame: UiFrame }) {
  const devices = devicesFrom(frame);
  const [selectedId, setSelectedId] = useState("cpu");
  const dev = devices.find((d) => d.id === selectedId) ?? devices[0];
  const max = maxFor(dev, frame);
  const primary = frame.history[dev.primary] ?? [];
  const secondary = dev.secondary ? frame.history[dev.secondary] ?? [] : undefined;
  const maxLabel = dev.unit === "%" ? "100%" : `${fmt(max, max < 10 ? 1 : 0)} ${dev.unit}`;

  return (
    <section className="perf">
      <DeviceList frame={frame} devices={devices} selected={dev.id} onSelect={setSelectedId} />
      <div className={`main ${colorFor(dev, frame)}`}>
        <div className="mhead"><h2>{dev.name}</h2></div>
        <div className="legend">
          <span>{dev.scale}</span>
          <span className="k">
            {dev.legend.map((k, i) => (
              <span key={k}><i className={i ? "dash" : ""} />{k}</span>
            ))}
          </span>
        </div>
        <div className="big">
          <HistoryChart primary={primary} secondary={secondary} max={max} secondaryMax={dev.secondaryMax} width={600} height={200} slots={primary.length} />
          <div className="scan" />
          <span className="maxlabel">{maxLabel}</span>
        </div>
        <div className="axis"><span>60 seconds</span><span>now</span></div>
        <StatsRow dev={dev} frame={frame} />
      </div>
    </section>
  );
}
