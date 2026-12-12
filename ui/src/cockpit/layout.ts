import type { Mode } from "../types";

export type GaugeKind = "cpu" | "gpu" | "fps" | "ram";

export interface Layout {
  left: GaugeKind;
  center: GaugeKind;
  right: GaugeKind;
}

export function layoutFor(mode: Mode): Layout {
  return mode === "gaming"
    ? { left: "cpu", center: "gpu", right: "fps" }
    : { left: "gpu", center: "cpu", right: "ram" };
}
