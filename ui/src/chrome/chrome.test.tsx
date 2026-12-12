import { render, screen, fireEvent, within, act } from "@testing-library/react";
import { AlertBanner } from "./AlertBanner";
import { SettingsDrawer, validate } from "./SettingsDrawer";
import { DriverNotice } from "./DriverNotice";
import type { Settings } from "../types";
import * as bridge from "../bridge";
import { App } from "../App";
import { dispatch, resetStore } from "../store";

const settings = (): Settings => ({
  monitorDeviceName: "\\\\.\\DISPLAY1",
  alwaysOnTop: true,
  launchWithWindows: false,
  autoDetectGames: true,
  refreshMs: 500,
  thresholds: {
    gpuTemp: { warn: 75, hot: 84, exitMargin: 3, lowerIsWorse: false },
    gpuHotspot: { warn: 95, hot: 105, exitMargin: 3, lowerIsWorse: false },
    cpuTemp: { warn: 70, hot: 80, exitMargin: 3, lowerIsWorse: false },
  },
  fpsAbsolute: false,
  fpsWarn: 90,
  fpsHot: 60,
  placement: null,
});

const monitors = [
  { deviceName: "\\\\.\\DISPLAY1", label: "Monitor 1 · 2560×1440 (primary)" },
  { deviceName: "\\\\.\\DISPLAY2", label: "Monitor 2 · 1920×1080" },
];

afterEach(() => {
  vi.restoreAllMocks();
  resetStore();
  sessionStorage.clear();
});

describe("AlertBanner", () => {
  it("renders title and detail", () => {
    render(<AlertBanner alert={{ title: "GPU HOTSPOT CRITICAL", detail: "106°C" }} />);
    expect(screen.getByText("GPU HOTSPOT CRITICAL")).toBeInTheDocument();
    expect(screen.getByText("106°C")).toBeInTheDocument();
    expect(screen.getByRole("alert")).toHaveClass("show");
  });

  it("is hidden when alert is null", () => {
    render(<AlertBanner alert={null} />);
    expect(screen.queryByRole("alert")).toBeNull();
  });

  it("app root gets class alarm while an alert is active", () => {
    const frame = {
      mode: "gaming", modeTag: null, driverAvailable: true, metrics: {}, fans: [], threads: [], peaks: {},
      alert: { title: "GPU TEMPERATURE CRITICAL", detail: "86°C" }, history: {},
      details: {
        cpu: { tempC: null, loadPct: null, powerW: null, clockMhz: null, threadLoadPct: [] },
        gpu: { tempC: null, hotspotC: null, loadPct: null, powerW: null, clockMhz: null, vramUsedGb: null, vramTotalGb: null },
        memory: { usedGb: null, totalGb: null, committedGb: null, commitLimitGb: null, cachedGb: null, speedMts: null },
        disks: [], networks: [],
      },
    } as const;
    const { container } = render(<App />);
    act(() => dispatch({ type: "frame", data: structuredClone(frame) as never }));
    expect(container.querySelector(".app")).toHaveClass("alarm");
  });
});

describe("SettingsDrawer", () => {
  it("sends saveSettings with edited thresholds and the picked monitor", () => {
    const sendSpy = vi.spyOn(bridge, "send").mockImplementation(() => {});
    render(<SettingsDrawer open settings={settings()} monitors={monitors} onClose={() => {}} />);

    fireEvent.change(screen.getByLabelText("Display"), { target: { value: "\\\\.\\DISPLAY2" } });
    const gpu = screen.getByRole("group", { name: "GPU temp" });
    fireEvent.change(within(gpu).getByLabelText("Warn"), { target: { value: "70" } });
    fireEvent.change(within(gpu).getByLabelText("Hot"), { target: { value: "80" } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(sendSpy).toHaveBeenCalledTimes(1);
    const msg = sendSpy.mock.calls[0][0] as { type: string; data: Settings };
    expect(msg.type).toBe("saveSettings");
    expect(msg.data.monitorDeviceName).toBe("\\\\.\\DISPLAY2");
    expect(msg.data.thresholds.gpuTemp).toMatchObject({ warn: 70, hot: 80 });
    expect(msg.data.thresholds.cpuTemp).toMatchObject({ warn: 70, hot: 80 });
  });

  it("rejects warn >= hot inline and does not save", () => {
    const sendSpy = vi.spyOn(bridge, "send").mockImplementation(() => {});
    render(<SettingsDrawer open settings={settings()} monitors={monitors} onClose={() => {}} />);
    const cpu = screen.getByRole("group", { name: "CPU temp" });
    fireEvent.change(within(cpu).getByLabelText("Warn"), { target: { value: "85" } });
    expect(within(cpu).getByText("Warn must be below hot")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Save" })).toBeDisabled();
    fireEvent.click(screen.getByRole("button", { name: "Save" }));
    expect(sendSpy).not.toHaveBeenCalled();
  });

  it("absolute FPS requires warn above hot", () => {
    const s = { ...settings(), fpsAbsolute: true, fpsWarn: 50, fpsHot: 60 };
    expect(validate(s).fps).toBe("Warn must be above hot");
    expect(validate({ ...s, fpsWarn: 90 }).fps).toBeUndefined();
    expect(validate({ ...s, fpsAbsolute: false }).fps).toBeUndefined();
  });
});

describe("DriverNotice", () => {
  it("shows when the driver is unavailable and its button asks the host to open the PawnIO page", () => {
    const sendSpy = vi.spyOn(bridge, "send").mockImplementation(() => {});
    render(<DriverNotice driverAvailable={false} />);
    fireEvent.click(screen.getByRole("button", { name: /Get PawnIO/ }));
    expect(sendSpy).toHaveBeenCalledWith({ type: "openPawnIoPage" });
  });

  it("is hidden when the driver is available", () => {
    render(<DriverNotice driverAvailable />);
    expect(screen.queryByRole("status")).toBeNull();
  });

  it("dismissal lasts for the session only", () => {
    const { unmount } = render(<DriverNotice driverAvailable={false} />);
    fireEvent.click(screen.getByRole("button", { name: "Dismiss" }));
    expect(screen.queryByRole("status")).toBeNull();
    unmount();
    render(<DriverNotice driverAvailable={false} />);
    expect(screen.queryByRole("status")).toBeNull();
    expect(localStorage.length).toBe(0);
    sessionStorage.clear();
  });
});
