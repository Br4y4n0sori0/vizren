import { useEffect, useRef } from "react";
import type { FanView } from "../types";
import { isNum } from "../format";
import { useAnimationBudget } from "../store";

const BLADES = [0, 72, 144, 216, 288];
const MAX_DEG_PER_SEC = 540; // stays below the strobe range
const DEG_PER_RPM = 0.22;

interface Spin {
  rotor: SVGGElement | null;
  blur: SVGCircleElement | null;
  angle: number;
  current: number;
  target: number;
}

const reducedMotion = () => typeof window.matchMedia === "function" && window.matchMedia("(prefers-reduced-motion: reduce)").matches;

/** Fans with a null RPM have no sensor and are not drawn; 0 RPM is shown as "ZERO RPM". */
export function Fans({ fans }: { fans: FanView[] }) {
  const visible = fans.filter((f) => isNum(f.rpm));
  const spins = useRef<Map<string, Spin>>(new Map());
  const { fpsCap, paused } = useAnimationBudget();

  for (const f of visible) {
    const s = spins.current.get(f.label);
    if (s) s.target = f.rpm!;
    else spins.current.set(f.label, { rotor: null, blur: null, angle: 0, current: 0, target: f.rpm! });
  }

  useEffect(() => {
    if (paused || reducedMotion() || typeof requestAnimationFrame !== "function") return;
    let raf = 0;
    let last = performance.now();
    let acc = 0;
    const frameMs = 1000 / fpsCap;
    const loop = (now: number) => {
      raf = requestAnimationFrame(loop);
      acc += now - last;
      last = now;
      if (acc < frameMs - 1) return; // skip frames down to the cap
      const dt = Math.min(0.1, acc / 1000);
      acc = 0;
      for (const s of spins.current.values()) {
        if (!s.rotor) continue;
        s.current += (s.target - s.current) * Math.min(1, dt * 2); // eased speed
        const deg = Math.min(MAX_DEG_PER_SEC, s.current * DEG_PER_RPM);
        s.angle = (s.angle + deg * dt) % 360;
        s.rotor.setAttribute("transform", `rotate(${s.angle.toFixed(2)} 50 50)`);
        s.rotor.style.opacity = String(1 - Math.min(0.35, s.current / 8000));
        s.blur?.setAttribute("opacity", String(Math.min(0.22, s.current / 12000)));
      }
    };
    raf = requestAnimationFrame(loop);
    return () => cancelAnimationFrame(raf);
  }, [fpsCap, paused]);

  return (
    <div className="fans">
      {visible.map((f) => {
        const spin = spins.current.get(f.label)!;
        return (
          <div className="fan" key={f.label}>
            <svg viewBox="0 0 100 100" aria-hidden="true">
              <circle cx="50" cy="50" r="46" fill="none" stroke="#1a2230" strokeWidth="2" />
              <circle cx="50" cy="50" r="46" style={{ fill: "none", stroke: "var(--ice)" }} strokeWidth="2" strokeDasharray="4 6" opacity=".35" />
              <circle ref={(el) => { spin.blur = el; }} className="blur" cx="50" cy="50" r="30" style={{ fill: "var(--ice)" }} opacity="0" />
              <g ref={(el) => { spin.rotor = el; }}>
                {BLADES.map((r) => (
                  <path key={r} transform={`rotate(${r} 50 50)`} d="M50 50 C 52 34, 64 22, 78 22 C 76 36, 64 46, 50 50Z" style={{ fill: "var(--ice)" }} opacity=".85" />
                ))}
                <circle cx="50" cy="50" r="9" style={{ fill: "#0b1018", stroke: "var(--ice)" }} strokeWidth="1.5" />
              </g>
            </svg>
            <div className="rpm">
              {f.rpm! > 0 ? Math.round(f.rpm!) : "0"}
              <small>{f.rpm! > 0 ? "RPM" : "ZERO RPM"}</small>
            </div>
            <div className="who">{f.label}</div>
          </div>
        );
      })}
      {visible.length === 0 && <div className="empty">No fan sensors</div>}
    </div>
  );
}
