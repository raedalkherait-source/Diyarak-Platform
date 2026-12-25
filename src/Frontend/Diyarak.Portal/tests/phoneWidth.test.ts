import { readFileSync } from "node:fs";
import { join } from "node:path";
import { describe, expect, it } from "vitest";

const css = readFileSync(join(__dirname, "..", "app", "globals.css"), "utf8");

// A bare `1fr` column grows with its widest content. The strip of thumbnails made the page of any
// listing with four photos or more wider than a phone, and cut off its photo and contact button.
describe("page width on phones", () => {
  it("has no grid column that grows with its content", () => {
    const columns = [...css.matchAll(/grid-template-columns:\s*([^;}]+)/g)].map((match) => match[1]!.trim());
    expect(columns.length).toBeGreaterThan(20);
    expect(columns.filter((value) => /\dfr/.test(value.replace(/minmax\([^)]*\)/g, "")))).toEqual([]);
    expect(css).toMatch(/\.my-list \{[^}]*grid-template-columns: minmax\(0, 1fr\)/);
  });

  it("breaks long words and links that users type", () => {
    expect(css).toMatch(/\nbody \{[^}]*overflow-wrap: break-word;/);
  });
});
