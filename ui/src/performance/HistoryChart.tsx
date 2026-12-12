import { isNum } from "../format";

type Series = (number | null)[];

/** Points right-aligned in `slots` columns; null values break the line (never drawn as 0). */
function segments(values: Series, max: number, w: number, h: number, slots: number): [number, number][][] {
  const n = Math.max(2, slots);
  const step = w / (n - 1);
  const offset = (n - values.length) * step;
  const out: [number, number][][] = [];
  let cur: [number, number][] = [];
  values.forEach((v, i) => {
    if (!isNum(v)) {
      if (cur.length) out.push(cur);
      cur = [];
      return;
    }
    const y = h - Math.min(1, Math.max(0, v / max)) * (h - 4);
    cur.push([offset + i * step, y]);
  });
  if (cur.length) out.push(cur);
  return out;
}

const pt = ([x, y]: [number, number]) => `${x.toFixed(1)} ${y.toFixed(1)}`;

export function linePath(values: Series, max: number, w: number, h: number, slots: number): string {
  return segments(values, max, w, h, slots)
    .map((seg) => seg.map((p, i) => (i ? "L" : "M") + pt(p)).join(""))
    .join("");
}

export function areaPath(values: Series, max: number, w: number, h: number, slots: number): string {
  return segments(values, max, w, h, slots)
    .filter((seg) => seg.length > 1)
    .map((seg) => "M" + pt(seg[0]) + seg.slice(1).map((p) => "L" + pt(p)).join("") + `L${seg[seg.length - 1][0].toFixed(1)} ${h}L${seg[0][0].toFixed(1)} ${h}Z`)
    .join("");
}

interface Props {
  primary: Series;
  secondary?: Series;
  max: number;
  secondaryMax?: number;
  width: number;
  height: number;
  slots: number;
  className?: string;
}

export function HistoryChart({ primary, secondary, max, secondaryMax, width, height, slots, className }: Props) {
  return (
    <svg className={className} viewBox={`0 0 ${width} ${height}`} preserveAspectRatio="none" aria-hidden="true">
      <path className="ar" d={areaPath(primary, max, width, height, slots)} />
      <path className="ln" d={linePath(primary, max, width, height, slots)} />
      {secondary && <path className="ln2" d={linePath(secondary, secondaryMax ?? max, width, height, slots)} />}
    </svg>
  );
}
