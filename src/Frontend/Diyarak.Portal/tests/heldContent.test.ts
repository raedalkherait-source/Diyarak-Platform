import { readFileSync } from "node:fs";
import { createRequire } from "node:module";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { showHeldContent } from "@/lib/heldContent";

describe("the part of a page that waits for a frame", () => {
  const show = vi.fn();
  const page = { $RB: undefined as unknown[] | undefined, $RV: undefined as ((held: unknown[]) => void) | undefined };
  const document = { readyState: "interactive" };

  beforeEach(() => {
    vi.useFakeTimers();
    show.mockReset();
    page.$RB = page.$RV = undefined;
    document.readyState = "interactive";
    new Function("window", "document", "setInterval", "clearInterval", showHeldContent)(page, document, setInterval, clearInterval);
  });
  afterEach(() => vi.useRealTimers());

  it("is shown once when no frame comes", () => {
    vi.advanceTimersByTime(700);
    page.$RB = ["template", "part"];
    page.$RV = show;
    vi.advanceTimersByTime(500);
    expect(show).not.toHaveBeenCalled();
    vi.advanceTimersByTime(3000);
    expect(show).toHaveBeenCalledExactlyOnceWith(["template", "part"]);
    expect(page.$RB).toEqual([]);
  });

  it("is left to React when the frame comes, and the timer ends with the page", () => {
    page.$RB = ["template", "part"];
    page.$RV = show;
    vi.advanceTimersByTime(600);
    page.$RB.length = 0;
    vi.advanceTimersByTime(3000);
    document.readyState = "complete";
    vi.advanceTimersByTime(500);
    expect(show).not.toHaveBeenCalled();
    expect(vi.getTimerCount()).toBe(0);
  });

  it("still has these names in React", () => {
    const next = createRequire(import.meta.url).resolve("next/package.json");
    const react = readFileSync(next.replace("package.json", "dist/compiled/react-dom/cjs/react-dom-server.node.production.js"), "utf8");
    expect(react).toContain("$RB=[];$RV=function(a){");
    expect(react).toContain("$RB.push(a,b)");
  });
});
