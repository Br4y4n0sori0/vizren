import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import "@fontsource/michroma/400.css";
import "@fontsource/chakra-petch/400.css";
import "@fontsource/chakra-petch/500.css";
import "@fontsource/chakra-petch/600.css";
import "@fontsource/chakra-petch/700.css";
import "./styles/tokens.css";
import "./styles/app.css";
import { App } from "./App";
import { dispatch } from "./store";
import { listen, send } from "./bridge";

listen(dispatch);
send({ type: "ready" });

const demo = new URLSearchParams(location.search);
if (__DEMO__ && demo.has("demo")) {
  void import("./demo").then((m) => m.startDemo(demo.get("demo")));
}

createRoot(document.getElementById("root")!).render(
  <StrictMode>
    <App />
  </StrictMode>,
);
