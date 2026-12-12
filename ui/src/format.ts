export const isNum = (v: number | null | undefined): v is number => typeof v === "number" && Number.isFinite(v);

export const fmt = (v: number | null | undefined, digits = 0): string => (isNum(v) ? v.toFixed(digits) : "--");

export const clamp01 = (v: number) => Math.max(0, Math.min(1, v));

/** Temperature gauges span 30–95 °C. */
export const tempPct = (c: number | null | undefined) => (isNum(c) ? clamp01((c - 30) / 65) : null);
