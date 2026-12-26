import { readdirSync, readFileSync } from "node:fs";
import { join } from "node:path";
import { afterEach, describe, expect, it, vi } from "vitest";
import { newId } from "@/lib/newId";

const root = join(__dirname, "..");
const css = readFileSync(join(root, "app/globals.css"), "utf8").replace(/\/\*[\s\S]*?\*\//g, "");

describe("styles for older browsers", () => {
  const [styles, fallback] = css.split("@supports not (inset: 0)") as [string, string];

  it("has a fallback for every gap between flex items", () => {
    const missing: string[] = [];
    for (const [, selectors, body] of styles.matchAll(/([^{}]+)\{([^{}]*)\}/g)) {
      if (!/display:\s*(inline-)?flex/.test(body!) || !/(^|[\s;])gap:/.test(body!)) continue;
      for (const selector of selectors!.split(",").map((part) => part.trim().replace(/\s+/g, " ")))
        if (!fallback.includes(`${selector} > `)) missing.push(selector);
    }
    expect(missing).toEqual([]);
  });

  it("names sides of the page the old way", () => {
    expect(styles.match(/[\s;{](margin|padding|border|inset)-(inline|block)[a-z-]*:|[\s;{]inset:|:is\(|:where\(/g)).toBeNull();
  });
});

describe("a new id", () => {
  afterEach(() => vi.unstubAllGlobals());

  it("is a random UUID without crypto.randomUUID", () => {
    vi.stubGlobal("crypto", { getRandomValues: crypto.getRandomValues.bind(crypto) });
    const ids = Array.from({ length: 200 }, newId);
    expect(new Set(ids).size).toBe(200);
    for (const id of ids) expect(id).toMatch(/^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/);
  });

  it("is not made with crypto.randomUUID in the browser", () => {
    const files = ["components", "lib"].flatMap((folder) => readdirSync(join(root, folder)).map((name) => join(root, folder, name)));
    expect(files.filter((file) => !file.endsWith("newId.ts") && readFileSync(file, "utf8").includes("randomUUID"))).toEqual([]);
  });
});
