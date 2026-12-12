import { useState } from "react";
import { useAppState } from "./store";
import { TitleBar, type View } from "./chrome/TitleBar";
import { CockpitView } from "./cockpit/CockpitView";
import { PerformanceView } from "./performance/PerformanceView";

export function App() {
  const frame = useAppState((s) => s.frame);
  const settings = useAppState((s) => s.settings);
  const [view, setView] = useState<View>("cockpit");
  const [settingsOpen, setSettingsOpen] = useState(false);

  return (
    <div className={`app${frame?.alert ? " alarm" : ""}${settingsOpen ? " settings" : ""}`}>
      <TitleBar frame={frame} view={view} onView={setView} onSettings={() => setSettingsOpen((o) => !o)} />
      {!frame && <div className="waiting">Reading sensors…</div>}
      {frame && view === "cockpit" && <CockpitView frame={frame} settings={settings} />}
      {frame && view === "perf" && <PerformanceView frame={frame} />}
    </div>
  );
}
