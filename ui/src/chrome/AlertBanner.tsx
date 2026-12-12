import type { AlertView } from "../types";

/** Slide-in banner for temperature and throttling alerts. */
export function AlertBanner({ alert }: { alert: AlertView | null }) {
  if (!alert) return null;
  return (
    <div className="banner show" role="alert">
      <span className="dot" />
      <b>{alert.title}</b>
      <span>{alert.detail}</span>
    </div>
  );
}
