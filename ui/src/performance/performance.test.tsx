import { render } from "@testing-library/react";
import { devicesFrom, autoMax, statsFor } from "./devices";
import { linePath } from "./HistoryChart";
import type { UiFrame } from "../types";

const base = (): UiFrame => ({
  mode: "work",
  modeTag: null,
  driverAvailable: true,
  metrics: {},
  fans: [],
  threads: [],
  peaks: {},
  alert: null,
  history: { cpu: [10, 20], gpu: [1, 2], ram: [5, 6] },
  details: {
    cpu: { tempC: null, loadPct: 20, powerW: null, clockMhz: null, threadLoadPct: [] },
    gpu: { tempC: 40, hotspotC: 45, loadPct: 2, powerW: 10, clockMhz: 500, vramUsedGb: 1, vramTotalGb: 8 },
    memory: { usedGb: 6, totalGb: 48, committedGb: null, commitLimitGb: null, cachedGb: null, speedMts: null },
    disks: [
      { name: "SSD", readMBs: 1, writeMBs: 2, activePct: 3, responseMs: null, tempC: null },
      { name: "Ghost", readMBs: null, writeMBs: null, activePct: null, responseMs: null, tempC: null },
    ],
    networks: [{ name: "Ethernet 2", recvMbps: 5, sendMbps: 1, linkGbps: 2.5 }],
  },
});

describe("devicesFrom", () => {
  it("lists cpu, gpu, memory, disks with data and adapters", () => {
    expect(devicesFrom(base()).map((d) => d.id)).toEqual(["cpu", "gpu", "memory", "disk:SSD", "net:Ethernet 2"]);
  });

  it("omits a disk with all-null data", () => {
    expect(devicesFrom(base()).some((d) => d.id === "disk:Ghost")).toBe(false);
  });

  it("omits the gpu when it reports nothing", () => {
    const f = base();
    f.details.gpu = { tempC: null, hotspotC: null, loadPct: null, powerW: null, clockMhz: null, vramUsedGb: null, vramTotalGb: null };
    f.history.gpu = [null, null];
    expect(devicesFrom(f).some((d) => d.id === "gpu")).toBe(false);
  });
});

describe("statsFor", () => {
  it("omits stats with null values instead of showing 0", () => {
    const cpu = devicesFrom(base()).find((d) => d.id === "cpu")!;
    const keys = statsFor(cpu, base()).map((s) => s.key);
    expect(keys).toContain("UTILIZATION");
    expect(keys).not.toContain("TEMP");
    expect(keys).not.toContain("POWER");
  });

  it("network shows receive, send, link and adapter, no ping", () => {
    const net = devicesFrom(base()).find((d) => d.id === "net:Ethernet 2")!;
    expect(statsFor(net, base()).map((s) => s.key)).toEqual(["RECEIVE", "SEND", "LINK", "ADAPTER"]);
  });
});

describe("autoMax", () => {
  it("is 1.15 x the max of the visible series", () => {
    expect(autoMax([[10, 100], [null, 80]], 50)).toBeCloseTo(115);
  });

  it("never drops below the floor", () => {
    expect(autoMax([[1, 2], [null]], 50)).toBe(50);
    expect(autoMax([[0.1]], 5)).toBe(5);
  });
});

describe("HistoryChart path", () => {
  it("skips null gaps instead of drawing to 0", () => {
    const d = linePath([10, null, 30], 100, 200, 100, 3);
    expect(d.match(/M/g)?.length).toBe(2);
    expect(d).not.toMatch(/ 100(\.0)?L/); // no point dropped to the baseline
  });

  it("is empty for an all-null series", () => {
    expect(linePath([null, null], 100, 200, 100, 2)).toBe("");
  });

  it("renders without crashing in the view", async () => {
    const { PerformanceView } = await import("./PerformanceView");
    const { container } = render(<PerformanceView frame={base()} />);
    expect(container.querySelectorAll(".dev")).toHaveLength(5);
  });
});
