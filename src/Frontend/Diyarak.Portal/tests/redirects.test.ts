import { describe, expect, it } from "vitest";
import { safeNextPath } from "@/lib/redirects";

describe("safeNextPath", () => {
  it("accepts valid relative path", () => {
    expect(safeNextPath("/my/listings")).toBe("/my/listings");
  });

  it("rejects null", () => {
    expect(safeNextPath(null)).toBe("/my");
  });

  it("rejects undefined", () => {
    expect(safeNextPath(undefined)).toBe("/my");
  });

  it("rejects empty string", () => {
    expect(safeNextPath("")).toBe("/my");
  });

  it("rejects protocol-relative URL (open redirect)", () => {
    expect(safeNextPath("//evil.com")).toBe("/my");
  });

  it("rejects path with backslash", () => {
    expect(safeNextPath("/my\\evil")).toBe("/my");
  });

  it("rejects absolute URL", () => {
    expect(safeNextPath("https://evil.com")).toBe("/my");
  });

  it("uses custom fallback", () => {
    expect(safeNextPath(null, "/")).toBe("/");
  });

  it("accepts root path", () => {
    expect(safeNextPath("/")).toBe("/");
  });

  it("accepts path with query string", () => {
    expect(safeNextPath("/search?q=test")).toBe("/search?q=test");
  });
});
