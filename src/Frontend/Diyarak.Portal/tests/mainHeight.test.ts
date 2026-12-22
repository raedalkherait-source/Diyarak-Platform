import { readFileSync } from "node:fs";
import { join } from "node:path";
import { describe, expect, it } from "vitest";

const css = readFileSync(join(__dirname, "..", "app", "globals.css"), "utf8");

describe("layout while a page streams", () => {
  it("keeps the footer below the fold, so it does not move when the skeleton is replaced", () => {
    const rule = css.match(/#main-content\s*\{([^}]*min-height[^}]*)\}/)?.[1] ?? "";
    expect(rule).toContain("min-height: 100svh");
  });
});
