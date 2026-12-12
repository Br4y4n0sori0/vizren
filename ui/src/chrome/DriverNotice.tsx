import { useState } from "react";
import { send } from "../bridge";

const KEY = "cockpit.driverNoticeDismissed";

/** Explains missing CPU temperature/power/fans when the PawnIO driver is absent. Dismissal lasts for this session. */
export function DriverNotice({ driverAvailable }: { driverAvailable: boolean }) {
  const [dismissed, setDismissed] = useState(() => sessionStorage.getItem(KEY) === "1");
  if (driverAvailable || dismissed) return null;

  const dismiss = () => {
    sessionStorage.setItem(KEY, "1");
    setDismissed(true);
  };

  return (
    <div className="notice" role="status">
      <div>
        <b>CPU temperature, power and fan speeds need the PawnIO driver.</b>
        <span>Install it once, then restart Cockpit. Everything else works without it.</span>
      </div>
      <button className="primary" onClick={() => send({ type: "openPawnIoPage" })}>Get PawnIO</button>
      <button aria-label="Dismiss" className="ghost" onClick={dismiss}>✕</button>
    </div>
  );
}
