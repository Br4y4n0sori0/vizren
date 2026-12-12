import { useState } from "react";
import { useAppState } from "./store";
import { TitleBar, type View } from "./chrome/TitleBar";
import { AlertBanner } from "./chrome/AlertBanner";
import { DriverNotice } from "./chrome/DriverNotice";
import { SettingsDrawer } from "./chrome/SettingsDrawer";
import { CockpitView } from "./cockpit/CockpitView";
import { PerformanceView } from "./performance/PerformanceView";

export function App() {
  const frame = useAppState((s) => s.frame);
  const settings = useAppState((s) => s.settings);
  const monitors = useAppState((s) => s.monitors);
  const [view, setView] = useState<View>("cockpit");
  const [settingsOpen, setSettingsOpen] = useState(false);

  return (
    <div className={`app${frame?.alert ? " alarm" : ""}${settingsOpen ? " settings" : ""}`}>
      <TitleBar frame={frame} view={view} onView={setView} onSettings={() => setSettingsOpen((o) => !o)} />
      <AlertBanner alert={frame?.alert ?? null} />
      {!frame && <div className="waiting">Reading sensors…</div>}
      {frame && view === "cockpit" && <CockpitView frame={frame} settings={settings} />}
      {frame && view === "perf" && <PerformanceView frame={frame} />}
      {frame && <DriverNotice driverAvailable={frame.driverAvailable} />}
      <div className="scrim" onClick={() => setSettingsOpen(false)} />
      <SettingsDrawer open={settingsOpen} settings={settings} monitors={monitors} onClose={() => setSettingsOpen(false)} />
    </div>
  );
}
