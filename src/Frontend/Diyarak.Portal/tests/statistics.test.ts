import { describe, expect, it } from "vitest";
import { isLikelyBot, niceMax } from "@/lib/statistics";

describe("isLikelyBot", () => {
  it("detects Googlebot", () => {
    expect(isLikelyBot("Mozilla/5.0 (compatible; Googlebot/2.1)")).toBe(true);
  });

  it("detects WhatsApp preview", () => {
    expect(isLikelyBot("WhatsApp/2.21.4.22")).toBe(true);
  });

  it("detects curl", () => {
    expect(isLikelyBot("curl/7.68.0")).toBe(true);
  });

  it("returns true for null user agent", () => {
    expect(isLikelyBot(null)).toBe(true);
  });

  it("returns false for real mobile browser", () => {
    expect(isLikelyBot("Mozilla/5.0 (iPhone; CPU iPhone OS 15_0 like Mac OS X)")).toBe(false);
  });

  it("returns false for real desktop browser", () => {
    expect(isLikelyBot("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36")).toBe(false);
  });
});

describe("niceMax", () => {
  it("returns at least 5 (nice ceiling of minimum 4)", () => {
    expect(niceMax([0, 0, 0])).toBe(5);
  });

  it("rounds up to nice number", () => {
    expect(niceMax([7])).toBe(10);
  });

  it("handles exact powers of 10", () => {
    expect(niceMax([100])).toBe(100);
  });

  it("rounds 350 to 500", () => {
    expect(niceMax([350])).toBe(500);
  });

  it("handles empty array", () => {
    expect(niceMax([])).toBe(5);
  });
});
