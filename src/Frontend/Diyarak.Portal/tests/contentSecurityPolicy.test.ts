import { NextRequest } from "next/server";
import { afterEach, describe, expect, it, vi } from "vitest";
import { contentSecurityPolicy, createNonce } from "@/lib/contentSecurityPolicy";
import { middleware } from "@/middleware";

vi.mock("server-only", () => ({}));

const directive = (policy: string, name: string) => policy.split("; ").find((part) => part.startsWith(`${name} `));

afterEach(() => vi.unstubAllEnvs());

describe("the content security policy (ADR-0122)", () => {
  it("runs only this site's scripts and those with the page's nonce", () => {
    const policy = contentSecurityPolicy("abc");
    expect(directive(policy, "script-src")).toBe("script-src 'self' 'nonce-abc'");
    expect(directive(policy, "script-src-attr")).toBe("script-src-attr 'none'");
    expect(directive(policy, "default-src")).toBe("default-src 'self'");
    for (const name of ["object-src", "frame-src", "frame-ancestors"]) expect(directive(policy, name)).toBe(`${name} 'none'`);
    for (const name of ["connect-src", "base-uri", "form-action"]) expect(directive(policy, name)).toBe(`${name} 'self'`);
  });

  it("lets only the development server evaluate code", () => {
    expect(directive(contentSecurityPolicy("abc", true), "script-src")).toContain("'unsafe-eval'");
  });

  it.each([
    ["", " https://tile.openstreetmap.org"],
    ["https://tiles.example.com/{z}/{x}/{y}.png?key=1", " https://tiles.example.com"],
    ["https://{s}.tiles.example.com/{z}/{x}/{y}.png", " https://*.tiles.example.com"],
    ["https://mt{s}.example.com:8443/{z}/{x}/{y}.png", " https://*.example.com:8443"],
    ["/tiles/{z}/{x}/{y}.png", ""],
    ["https://bad;script-src *", " https://bad"],
  ])("allows the map tiles of %j", (tileUrl, source) => {
    vi.stubEnv("MAP_TILE_URL", tileUrl);
    const policy = contentSecurityPolicy("abc");
    expect(directive(policy, "img-src")).toBe(`img-src 'self' data: blob:${source}`);
    expect(policy.match(/script-src /g)).toHaveLength(1);
  });

  it("uses a new nonce each time", () => {
    expect(new Set(Array.from({ length: 50 }, createNonce)).size).toBe(50);
    expect(createNonce()).toMatch(/^[A-Za-z0-9+/]{22}==$/);
  });
});

describe("the middleware", () => {
  const visit = (path: string, headers: Record<string, string> = {}) => middleware(new NextRequest(`http://localhost:3000${path}`, { headers }));

  it.each([
    ["a page", "/faq", {}],
    ["a prefetch", "/faq", { purpose: "prefetch" }],
  ])("gives %s the policy, and Next.js the same one", async (_name, path, headers) => {
    const response = await visit(path, headers);
    const policy = response.headers.get("content-security-policy");
    expect(policy).toMatch(/script-src 'self' 'nonce-[^']{24}'/);
    expect(response.headers.get("x-middleware-request-content-security-policy")).toBe(policy);
    expect((await visit(path, headers)).headers.get("content-security-policy")).not.toBe(policy);
  });

  it("does not take a policy from the visitor", async () => {
    const response = await visit("/faq", { "content-security-policy": "script-src 'nonce-known'" });
    expect(response.headers.get("x-middleware-request-content-security-policy")).not.toContain("known");
  });

  it("lets the waiting page's script run", async () => {
    vi.stubGlobal("fetch", vi.fn(async () => new Response("{}", { status: 503 })));
    const response = await visit("/my", { cookie: "diyarak_refresh=r" });
    vi.unstubAllGlobals();
    expect(response.status).toBe(503);
    const nonce = /'nonce-([^']+)'/.exec(response.headers.get("content-security-policy")!)![1];
    expect(await response.text()).toContain(`<script nonce="${nonce}">`);
  });
});
