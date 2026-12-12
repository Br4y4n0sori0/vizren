import { useSyncExternalStore } from "react";
import type { HostMessage, MonitorInfo, Settings, UiFrame } from "./types";

export interface AppState {
  frame: UiFrame | null;
  settings: Settings | null;
  monitors: MonitorInfo[];
  hidden: boolean;
}

let state: AppState = { frame: null, settings: null, monitors: [], hidden: false };
const listeners = new Set<() => void>();

const set = (patch: Partial<AppState>) => {
  state = { ...state, ...patch };
  listeners.forEach((l) => l());
};

export function dispatch(msg: HostMessage): void {
  switch (msg.type) {
    case "frame": set({ frame: msg.data }); break;
    case "settings": set({ settings: msg.data }); break;
    case "monitors": set({ monitors: msg.data }); break;
    case "visibility": set({ hidden: msg.data.hidden }); break;
  }
}

/** Test helper: reset to the initial state. */
export function resetStore(): void {
  state = { frame: null, settings: null, monitors: [], hidden: false };
  listeners.forEach((l) => l());
}

const subscribe = (l: () => void) => {
  listeners.add(l);
  return () => listeners.delete(l);
};

export function useAppState<T>(select: (s: AppState) => T): T {
  return useSyncExternalStore(subscribe, () => select(state));
}

export const useFrame = () => useAppState((s) => s.frame);
export const useSettings = () => useAppState((s) => s.settings);

export interface AnimationBudget {
  fpsCap: 30 | 60;
  paused: boolean;
}

/** Animations run at 30 fps while gaming and stop while the window is hidden. */
export function useAnimationBudget(): AnimationBudget {
  const gaming = useAppState((s) => s.frame?.mode === "gaming");
  const paused = useAppState((s) => s.hidden);
  return { fpsCap: gaming ? 30 : 60, paused };
}
