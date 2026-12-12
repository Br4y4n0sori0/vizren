import type { MouseEvent } from "react";
import type { UiFrame } from "../types";
import { fmt } from "../format";
import { send } from "../bridge";

export type View = "cockpit" | "perf";

const MODE_LABEL = { gaming: "GAMING", work: "WORK", idle: "IDLE" } as const;

interface Props {
  frame: UiFrame | null;
  view: View;
  onView: (v: View) => void;
  onSettings: () => void;
}

export function TitleBar({ frame, view, onView, onSettings }: Props) {
  const onMouseDown = (e: MouseEvent) => {
    if (e.button !== 0 || (e.target as HTMLElement).closest("button")) return;
    if (e.detail === 2) send({ type: "window", data: "maximize" });
    else send({ type: "window", data: "drag" });
  };

  return (
    <header className="titlebar" onMouseDown={onMouseDown}>
      <span className="brand">COCKPIT</span>
      <span className={`live${frame ? "" : " off"}`} />
      <div className="tabs" role="tablist">
        <button role="tab" aria-selected={view === "cockpit"} className={view === "cockpit" ? "on" : ""} onClick={() => onView("cockpit")}>COCKPIT</button>
        <button role="tab" aria-selected={view === "perf"} className={view === "perf" ? "on" : ""} onClick={() => onView("perf")}>PERFORMANCE</button>
      </div>
      {frame && (
        <div className="mode">
          <span>Mode</span>
          <b>{MODE_LABEL[frame.mode]}</b>
          {frame.modeTag && <span className="tag">{frame.modeTag}</span>}
        </div>
      )}
      <div className="spacer" />
      {frame && (
        <div className="meta">
          Peak&nbsp; GPU <b>{fmt(frame.peaks.gpuTemp)}°</b> · CPU <b>{fmt(frame.peaks.cpuTemp)}°</b>
        </div>
      )}
      <button className="icon-btn" title="Settings" aria-label="Settings" onClick={onSettings}>
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8">
          <circle cx="12" cy="12" r="3" />
          <path d="M19.4 15a1.7 1.7 0 00.3 1.8l.1.1a2 2 0 11-2.8 2.8l-.1-.1a1.7 1.7 0 00-1.8-.3 1.7 1.7 0 00-1 1.5V21a2 2 0 11-4 0v-.1a1.7 1.7 0 00-1.1-1.5 1.7 1.7 0 00-1.8.3l-.1.1a2 2 0 11-2.8-2.8l.1-.1a1.7 1.7 0 00.3-1.8 1.7 1.7 0 00-1.5-1H3a2 2 0 110-4h.1a1.7 1.7 0 001.5-1.1 1.7 1.7 0 00-.3-1.8l-.1-.1a2 2 0 112.8-2.8l.1.1a1.7 1.7 0 001.8.3H9a1.7 1.7 0 001-1.5V3a2 2 0 114 0v.1a1.7 1.7 0 001 1.5 1.7 1.7 0 001.8-.3l.1-.1a2 2 0 112.8 2.8l-.1.1a1.7 1.7 0 00-.3 1.8V9a1.7 1.7 0 001.5 1H21a2 2 0 110 4h-.1a1.7 1.7 0 00-1.5 1z" />
        </svg>
      </button>
      <div className="winctl">
        <button aria-label="Minimize" onClick={() => send({ type: "window", data: "minimize" })}>—</button>
        <button aria-label="Maximize" onClick={() => send({ type: "window", data: "maximize" })}>▢</button>
        <button aria-label="Close" className="close" onClick={() => send({ type: "window", data: "close" })}>✕</button>
      </div>
    </header>
  );
}
