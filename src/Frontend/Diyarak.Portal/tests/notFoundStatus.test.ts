import { existsSync, readFileSync } from "node:fs";
import { join } from "node:path";
import { describe, expect, it } from "vitest";

// A missing listing, agency or project must answer HTTP 404, not a soft 404 with status 200.
// Next.js can only send 404 if notFound() runs before the first byte is streamed, i.e. outside
// every Suspense boundary. A loading.tsx in a segment wraps that segment's children in Suspense,
// so no loading.tsx may sit above the [id] segment, and the existence check must live in the
// segment's layout.tsx (which renders outside that segment's own loading.tsx).
const app = join(__dirname, "..", "app");

const entityRoutes = [
  { segment: "listings", fetcher: "getListing(id)" },
  { segment: "agencies", fetcher: "getAgency(id, 1)" },
  { segment: "projects", fetcher: "getOffPlanProject(id)" },
  { segment: "contractors", fetcher: "getContractor(id)" },
];

describe("entity pages return a real 404 for missing ids", () => {
  it.each(entityRoutes)("no loading.tsx wraps /$segment/[id]", ({ segment }) => {
    expect(existsSync(join(app, "loading.tsx"))).toBe(false);
    expect(existsSync(join(app, segment, "loading.tsx"))).toBe(false);
  });

  it.each(entityRoutes)("/$segment/[id]/layout.tsx gates existence with notFound()", ({ segment, fetcher }) => {
    const layout = readFileSync(join(app, segment, "[id]", "layout.tsx"), "utf8");
    expect(layout).toContain(fetcher);
    expect(layout).toContain("notFound()");
  });

  it("memoises entity lookups so the layout gate does not double-fetch", () => {
    const api = readFileSync(join(__dirname, "..", "lib", "api.ts"), "utf8");
    for (const name of ["getListing", "getAgency", "getOffPlanProject", "getContractor"]) {
      expect(api).toMatch(new RegExp(`export const ${name} = cache\\(`));
    }
  });

  it("keeps the agency page and its metadata on the same cache key as the gate", () => {
    const page = readFileSync(join(app, "agencies", "[id]", "page.tsx"), "utf8");
    // pageNumber() defaults to 1, matching getAgency(id, 1) in the layout.
    expect(page).toMatch(/Number\(value \?\? "1"\)/);
  });

  it("keeps the not-found page Arabic and noindex", () => {
    const notFound = readFileSync(join(app, "not-found.tsx"), "utf8");
    expect(notFound).toContain("الصفحة غير موجودة");
    expect(notFound).toMatch(/index:\s*false/);
  });
});
