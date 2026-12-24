import { readdirSync } from "node:fs";
import { join, relative } from "node:path";
import { describe, expect, it } from "vitest";

// Server actions that refresh a page in place (revalidatePath, a redirect back to the same page,
// router.refresh) usually never showed the refreshed page in production when any loading.tsx sat
// above that page: the change was saved, but the button stayed on "saving…" (ADR-0101). Every page
// under /my and /admin has such actions, so none of them may have a loading.tsx above it.
const app = join(__dirname, "..", "app");

function loadingFiles(directory: string): string[] {
  return readdirSync(directory, { withFileTypes: true }).flatMap((entry) => {
    const path = join(directory, entry.name);
    if (entry.isDirectory()) return loadingFiles(path);
    return /^loading\.(tsx|ts|jsx|js)$/.test(entry.name) ? [relative(app, path)] : [];
  });
}

describe("pages with server actions have no loading boundary above them", () => {
  it.each(["my", "admin"])("no loading file under /%s", (root) => {
    expect(loadingFiles(join(app, root))).toEqual([]);
  });

  it("no loading file at the root, which would wrap every page", () => {
    expect(readdirSync(app).filter((name) => /^loading\./.test(name))).toEqual([]);
  });
});
