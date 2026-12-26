import { defineConfig } from "vitest/config";
import { fileURLToPath } from "node:url";

export default defineConfig({
  resolve: { alias: { "@": fileURLToPath(new URL(".", import.meta.url)) } },
  // tsconfig keeps JSX for Next ("preserve"); tests that render components compile it here.
  oxc: { jsx: { runtime: "automatic" } },
  test: {
    // Tests of an API that is down do not wait for it to come back (ADR-0152).
    env: { DIYARAK_API_RESTART_MS: "1" },
    include: ["tests/**/*.test.ts"],
    environment: "node",
  },
});
