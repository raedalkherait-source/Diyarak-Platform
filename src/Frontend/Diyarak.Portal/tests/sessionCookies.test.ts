import { describe, expect, it } from "vitest";
import { tokenExpiryMs, needsRenewal, renewBeforeExpiryMs } from "@/lib/sessionCookies";

function fakeJwt(exp: number): string {
  const header = btoa(JSON.stringify({ alg: "HS256" }));
  const payload = btoa(JSON.stringify({ exp }));
  return `${header}.${payload}.fakesig`;
}

describe("tokenExpiryMs", () => {
  it("extracts exp claim in milliseconds", () => {
    expect(tokenExpiryMs(fakeJwt(1700000000))).toBe(1700000000_000);
  });

  it("returns null for token without payload", () => {
    expect(tokenExpiryMs("headeronly")).toBeNull();
  });

  it("returns null for invalid base64", () => {
    expect(tokenExpiryMs("a.!!!.c")).toBeNull();
  });

  it("returns null when exp is missing", () => {
    const header = btoa("{}");
    const payload = btoa(JSON.stringify({ sub: "user" }));
    expect(tokenExpiryMs(`${header}.${payload}.sig`)).toBeNull();
  });

  it("handles URL-safe base64 characters", () => {
    const header = btoa(JSON.stringify({ alg: "HS256" }));
    const payload = btoa(JSON.stringify({ exp: 1700000000 }))
      .replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/, "");
    expect(tokenExpiryMs(`${header}.${payload}.sig`)).toBe(1700000000_000);
  });
});

describe("needsRenewal", () => {
  it("returns true when no access token", () => {
    expect(needsRenewal(undefined, Date.now())).toBe(true);
  });

  it("returns true when token expires within renewal window", () => {
    const exp = Math.floor((Date.now() + 60_000) / 1000);
    expect(needsRenewal(fakeJwt(exp), Date.now())).toBe(true);
  });

  it("returns false when token has plenty of time left", () => {
    const exp = Math.floor((Date.now() + renewBeforeExpiryMs + 300_000) / 1000);
    expect(needsRenewal(fakeJwt(exp), Date.now())).toBe(false);
  });

  it("returns true for unparseable token", () => {
    expect(needsRenewal("garbage", Date.now())).toBe(true);
  });
});
