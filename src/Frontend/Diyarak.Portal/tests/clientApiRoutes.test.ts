import { readdirSync, readFileSync, statSync } from "node:fs";
import { join, relative, sep } from "node:path";
import { describe, expect, it } from "vitest";

const portal = join(__dirname, "..");

function files(dir: string, pattern: RegExp): string[] {
  return readdirSync(dir).flatMap((name) => {
    const path = join(dir, name);
    if (statSync(path).isDirectory()) return files(path, pattern);
    return pattern.test(name) ? [path] : [];
  });
}

/** Route handlers under app/api, as path segments; dynamic segments stay as "[name]". */
const routes = files(join(portal, "app", "api"), /^route\.ts$/).map((file) =>
  relative(join(portal, "app"), file).split(sep).slice(0, -1),
);

function matchesRoute(path: string): boolean {
  const segments = path.replace(/^\//, "").split("?")[0]!.split("/");
  return routes.some(
    (route) =>
      route.length === segments.length &&
      route.every((part, i) => part === segments[i] || (/^\[.+\]$/.test(part) && segments[i] !== "")),
  );
}

describe("same-origin API calls", () => {
  // The browser can only reach the portal: /api/... must be one of the portal's own route
  // handlers. /tools/estimator and /my/projects once fetched API paths that only exist on the
  // Diyarak API, so they always looked empty (ADR-0087, ADR-0088).
  it("only call /api/ routes the portal serves", () => {
    const calls: string[] = [];
    for (const file of [...files(join(portal, "app"), /\.(ts|tsx)$/), ...files(join(portal, "components"), /\.(ts|tsx)$/)]) {
      for (const match of readFileSync(file, "utf8").matchAll(/fetch\(\s*[`"'](\/api\/[^`"']*)[`"']/g)) {
        const path = match[1]!.replace(/\$\{[^}]+\}/g, "x");
        if (!matchesRoute(path)) calls.push(`${relative(portal, file)}: ${match[1]}`);
      }
    }
    expect(calls).toEqual([]);
  });

  it("finds the calls it checks", () => {
    expect(matchesRoute("/api/favorites/x")).toBe(true);
    expect(matchesRoute("/api/market/offplan")).toBe(false);
    expect(matchesRoute("/api/public/price-reports")).toBe(false);
  });
});
