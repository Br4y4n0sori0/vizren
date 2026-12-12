/// <reference types="vitest/config" />
import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

export default defineConfig(({ mode }) => ({
  plugins: [react()],
  base: "./",
  define: { __DEMO__: JSON.stringify(mode !== "production") },
  server: { port: 5173, strictPort: true },
  build: { outDir: "dist", assetsInlineLimit: 0, sourcemap: false },
  test: {
    environment: "jsdom",
    globals: true,
    setupFiles: ["./src/test-setup.ts"],
    css: false,
  },
}));
