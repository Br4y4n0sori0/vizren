import type { HostMessage, UiMessage } from "./types";

interface WebView {
  postMessage(message: unknown): void;
  addEventListener(type: "message", listener: (e: { data: unknown }) => void): void;
}

const webview = (): WebView | undefined =>
  (window as unknown as { chrome?: { webview?: WebView } }).chrome?.webview;

export const inHost = (): boolean => webview() !== undefined;

export function send(message: UiMessage): void {
  webview()?.postMessage(message);
}

export function listen(onMessage: (message: HostMessage) => void): void {
  webview()?.addEventListener("message", (e) => {
    const msg = e.data as HostMessage | null;
    if (msg && typeof msg === "object" && "type" in msg) onMessage(msg);
  });
}
