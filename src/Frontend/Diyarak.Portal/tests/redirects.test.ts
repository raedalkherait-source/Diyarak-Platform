import { describe, expect, it } from "vitest";
import { safeNextPath, signInHref } from "@/lib/redirects";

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

it("a link to the sign-in page leads back to its page, but not to the start page (ADR-0252)", () => {
  expect(signInHref("/listings/1", "")).toBe("/login?next=%2Flistings%2F1");
  expect(signInHref("/search", "q=a&governorate=Aleppo")).toBe("/login?next=%2Fsearch%3Fq%3Da%26governorate%3DAleppo");
  expect(signInHref("/agencies/1", "", "reviews")).toBe("/login?next=%2Fagencies%2F1%23reviews");
  expect(signInHref("/", "")).toBe("/login");
  expect(signInHref("/login", "next=/my")).toBe("/login");
});
