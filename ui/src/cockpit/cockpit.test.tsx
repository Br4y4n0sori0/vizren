import { render, screen } from "@testing-library/react";
import { layoutFor } from "./layout";
import { Gauge } from "./Gauge";
import { Fans } from "./Fan";

describe("layoutFor", () => {
  it("gaming puts gpu center, cpu left, fps right", () => {
    expect(layoutFor("gaming")).toEqual({ left: "cpu", center: "gpu", right: "fps" });
  });

  it.each(["work", "idle"] as const)("%s puts cpu center, gpu left, ram right", (mode) => {
    expect(layoutFor(mode)).toEqual({ left: "gpu", center: "cpu", right: "ram" });
  });
});

describe("Gauge", () => {
  it.each([
    ["ok", "ok"],
    ["warn", "warn"],
    ["hot", "hot"],
    ["idle", "cool"],
    ["unknown", "cool"],
  ] as const)("maps state %s to class %s", (state, cls) => {
    const { container } = render(<Gauge label="GPU" value={60} unit="°C" pct={0.5} state={state} />);
    expect(container.firstElementChild).toHaveClass(cls);
  });

  it("shows -- when value is null", () => {
    render(<Gauge label="CPU" value={null} unit="°C" pct={null} state="unknown" />);
    expect(screen.getByTestId("gauge-num")).toHaveTextContent("--");
    expect(screen.getByTestId("gauge-num")).not.toHaveTextContent("0");
  });

  it("rounds the shown value", () => {
    render(<Gauge label="CPU" value={66.6} unit="°C" pct={0.5} state="ok" />);
    expect(screen.getByTestId("gauge-num")).toHaveTextContent("67°C");
  });
});

describe("Fans", () => {
  it("does not render fans with null rpm", () => {
    render(<Fans fans={[{ label: "CPU", rpm: 1200 }, { label: "CASE", rpm: null }, { label: "GPU", rpm: 0 }]} />);
    expect(screen.getByText("CPU")).toBeInTheDocument();
    expect(screen.getByText("GPU")).toBeInTheDocument();
    expect(screen.queryByText("CASE")).toBeNull();
    expect(screen.getByText("ZERO RPM")).toBeInTheDocument();
  });
});
