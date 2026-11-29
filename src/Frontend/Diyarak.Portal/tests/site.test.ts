import { describe, expect, it, beforeEach, afterEach } from "vitest";
import { siteUrl, jsonForScript } from "@/lib/site";

describe("siteUrl", () => {
  const original = process.env.PORTAL_PUBLIC_URL;

  afterEach(() => {
    if (original !== undefined) process.env.PORTAL_PUBLIC_URL = original;
    else delete process.env.PORTAL_PUBLIC_URL;
  });

  it("returns PORTAL_PUBLIC_URL without trailing slash", () => {
    process.env.PORTAL_PUBLIC_URL = "https://diyarak.app/";
    expect(siteUrl()).toBe("https://diyarak.app");
  });

  it("returns PORTAL_PUBLIC_URL as-is when no trailing slash", () => {
    process.env.PORTAL_PUBLIC_URL = "https://diyarak.app";
    expect(siteUrl()).toBe("https://diyarak.app");
  });

  it("falls back to localhost when unset", () => {
    delete process.env.PORTAL_PUBLIC_URL;
    expect(siteUrl()).toBe("http://localhost:3000");
  });
});

describe("jsonForScript", () => {
  it("escapes < and >", () => {
    expect(jsonForScript("<script>")).toContain("\\u003c");
    expect(jsonForScript("<script>")).toContain("\\u003e");
    expect(jsonForScript("<script>")).not.toContain("<");
  });

  it("escapes &", () => {
    expect(jsonForScript("a&b")).toContain("\\u0026");
    expect(jsonForScript("a&b")).not.toContain("&");
  });

  it("escapes line separators", () => {
    expect(jsonForScript("a b")).toContain("\\u2028");
    expect(jsonForScript("a b")).toContain("\\u2029");
  });

  it("produces valid JSON when parsed back", () => {
    const input = { name: "<script>alert('xss')</script>", url: "https://example.com?a=1&b=2" };
    const escaped = jsonForScript(input);
    expect(JSON.parse(escaped)).toEqual(input);
  });
});
