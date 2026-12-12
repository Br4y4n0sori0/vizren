import { useEffect, useState, type CSSProperties } from "react";
import type { MonitorInfo, Settings, ThresholdBand } from "../types";
import { send } from "../bridge";

type BandKey = "gpuTemp" | "gpuHotspot" | "cpuTemp";

export interface ValidationErrors {
  gpuTemp?: string;
  gpuHotspot?: string;
  cpuTemp?: string;
  fps?: string;
}

const BANDS: { key: BandKey; label: string }[] = [
  { key: "gpuTemp", label: "GPU temp" },
  { key: "gpuHotspot", label: "GPU hotspot" },
  { key: "cpuTemp", label: "CPU temp" },
];

const REFRESH = [250, 500, 1000, 2000];

export function validate(s: Settings): ValidationErrors {
  const e: ValidationErrors = {};
  for (const { key } of BANDS) {
    const b = s.thresholds[key];
    if (!Number.isFinite(b.warn) || !Number.isFinite(b.hot)) e[key] = "Enter both values";
    else if (b.warn >= b.hot) e[key] = "Warn must be below hot";
  }
  if (s.fpsAbsolute) {
    if (!Number.isFinite(s.fpsWarn) || !Number.isFinite(s.fpsHot)) e.fps = "Enter both values";
    else if (s.fpsWarn <= s.fpsHot) e.fps = "Warn must be above hot";
  }
  return e;
}

function Toggle({ label, checked, onChange }: { label: string; checked: boolean; onChange: (v: boolean) => void }) {
  return (
    <label className="opt">
      {label}
      <input type="checkbox" role="switch" className="sr" checked={checked} onChange={(e) => onChange(e.target.checked)} />
      <span className={`sw${checked ? " on" : ""}`} aria-hidden="true" />
    </label>
  );
}

/** Scale bar: positions of warn/hot on a 30–110 axis (reversed for FPS). */
const scaleStyle = (warn: number, hot: number, min: number, max: number, reverse = false) => {
  const pos = (v: number) => Math.max(0, Math.min(100, ((v - min) / (max - min)) * 100));
  return reverse
    ? ({ "--w": `${100 - pos(warn)}%`, "--h": `${100 - pos(hot)}%`, transform: "scaleX(-1)" } as CSSProperties)
    : ({ "--w": `${pos(warn)}%`, "--h": `${pos(hot)}%` } as CSSProperties);
};

function NumberField({ label, value, onChange }: { label: string; value: number; onChange: (v: number) => void }) {
  return (
    <label className="num-field">
      <span>{label}</span>
      <input type="number" aria-label={label} value={Number.isFinite(value) ? value : ""} onChange={(e) => onChange(e.target.value === "" ? NaN : Number(e.target.value))} />
    </label>
  );
}

interface Props {
  open: boolean;
  settings: Settings | null;
  monitors: MonitorInfo[];
  onClose: () => void;
}

export function SettingsDrawer({ open, settings, monitors, onClose }: Props) {
  const [draft, setDraft] = useState<Settings | null>(settings);
  useEffect(() => {
    if (open) setDraft(settings);
  }, [open, settings]);

  if (!draft) return <aside className="drawer" aria-hidden={!open} />;

  const errors = validate(draft);
  const invalid = Object.keys(errors).length > 0;
  const set = (patch: Partial<Settings>) => setDraft({ ...draft, ...patch });
  const setBand = (key: BandKey, patch: Partial<ThresholdBand>) =>
    setDraft({ ...draft, thresholds: { ...draft.thresholds, [key]: { ...draft.thresholds[key], ...patch } } });

  const save = () => {
    if (invalid) return;
    send({ type: "saveSettings", data: draft });
    onClose();
  };

  return (
    <aside className="drawer" aria-hidden={!open} aria-label="Settings">
      <h3>SETTINGS</h3>
      <div className="drawer-body">
        <div className="grp">
          <div className="lab">WINDOW</div>
          <label className="opt">
            Display
            <select aria-label="Display" className="chip" value={draft.monitorDeviceName ?? ""} onChange={(e) => set({ monitorDeviceName: e.target.value || null })}>
              {!draft.monitorDeviceName && <option value="">Current</option>}
              {monitors.map((m) => (
                <option key={m.deviceName} value={m.deviceName}>{m.label}</option>
              ))}
            </select>
          </label>
          <Toggle label="Always on top" checked={draft.alwaysOnTop} onChange={(v) => set({ alwaysOnTop: v })} />
          <Toggle label="Launch with Windows" checked={draft.launchWithWindows} onChange={(v) => set({ launchWithWindows: v })} />
        </div>

        <div className="grp">
          <div className="lab">MODE</div>
          <Toggle label="Auto-detect games" checked={draft.autoDetectGames} onChange={(v) => set({ autoDetectGames: v })} />
          <label className="opt">
            Refresh rate
            <select aria-label="Refresh rate" className="chip" value={draft.refreshMs} onChange={(e) => set({ refreshMs: Number(e.target.value) })}>
              {REFRESH.map((ms) => (
                <option key={ms} value={ms}>{ms} ms</option>
              ))}
            </select>
          </label>
        </div>

        <div className="grp">
          <div className="lab">THRESHOLDS</div>
          {BANDS.map(({ key, label }) => {
            const b = draft.thresholds[key];
            return (
              <fieldset key={key} className="thr" aria-label={label}>
                <span>{label}</span>
                <span className="vals">
                  <NumberField label="Warn" value={b.warn} onChange={(v) => setBand(key, { warn: v })} />
                  <NumberField label="Hot" value={b.hot} onChange={(v) => setBand(key, { hot: v })} />
                </span>
                <div className="scale" style={scaleStyle(b.warn, b.hot, 30, 110)} />
                {errors[key] && <div className="err">{errors[key]}</div>}
              </fieldset>
            );
          })}
          <fieldset className="thr" aria-label="FPS">
            <span>FPS</span>
            <span className="seg">
              <button className={!draft.fpsAbsolute ? "on" : ""} onClick={() => set({ fpsAbsolute: false })}>Relative</button>
              <button className={draft.fpsAbsolute ? "on" : ""} onClick={() => set({ fpsAbsolute: true })}>Absolute</button>
            </span>
            {draft.fpsAbsolute ? (
              <>
                <span className="vals wide">
                  <NumberField label="Warn below" value={draft.fpsWarn} onChange={(v) => set({ fpsWarn: v })} />
                  <NumberField label="Hot below" value={draft.fpsHot} onChange={(v) => set({ fpsHot: v })} />
                </span>
                <div className="scale" style={scaleStyle(draft.fpsWarn, draft.fpsHot, 0, 165, true)} />
              </>
            ) : (
              <div className="hint">Warns when the 1% low drops under 75% of the average, critical under 50%.</div>
            )}
            {errors.fps && <div className="err">{errors.fps}</div>}
          </fieldset>
        </div>
      </div>
      <div className="drawer-actions">
        <button className="ghost" onClick={onClose}>Cancel</button>
        <button className="primary" disabled={invalid} onClick={save}>Save</button>
      </div>
    </aside>
  );
}
