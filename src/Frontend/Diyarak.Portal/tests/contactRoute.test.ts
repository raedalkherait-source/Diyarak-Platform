import { NextRequest } from "next/server";
import { afterEach, describe, expect, it, vi } from "vitest";

const session = vi.hoisted(() => ({ token: null as string | null }));
vi.mock("@/lib/session", () => ({ getSessionToken: async () => session.token }));

import { GET } from "@/app/api/contact/[id]/route";
import { GET as getContractor } from "@/app/api/contact/contractor/[id]/route";
import { GET as getProject } from "@/app/api/contact/project/[id]/route";

const id = "49dcb706-e9be-4569-80d5-fa121cd1357c";

async function sentHeaders(): Promise<Record<string, string>> {
  const api = vi.fn(async (_url: string, _init: RequestInit) => new Response("{}", { status: 200 }));
  vi.stubGlobal("fetch", api);
  const request = new NextRequest(`http://portal/api/contact/${id}`, {
    headers: { "x-forwarded-for": "1.1.1.1, 10.1.2.3" },
  });
  expect((await GET(request, { params: Promise.resolve({ id }) })).status).toBe(200);
  return api.mock.calls[0]![1].headers as Record<string, string>;
}

describe("the phone number route", () => {
  afterEach(() => {
    vi.unstubAllGlobals();
    session.token = null;
  });

  // The API counts signed-in users apart from the others behind their address (ADR-0124).
  it("tells the API who is signed in", async () => {
    session.token = "token";
    expect(await sentHeaders()).toMatchObject({ Authorization: "Bearer token", "X-Forwarded-For": "10.1.2.3" });
  });

  // "This listing has no number" makes a visitor give up; an API that is down does not (ADR-0145).
  it.each([[404, 404], [500, 503], [502, 503], [429, 429]])("answers an API status of %i with %i", async (api, answer) => {
    vi.stubGlobal("fetch", async () => new Response("{}", { status: api }));
    expect((await GET(new NextRequest(`http://portal/api/contact/${id}`), { params: Promise.resolve({ id }) })).status).toBe(answer);
  });

  it("says whether signing in would help somebody who asked for too many (ADR-0254)", async () => {
    vi.stubGlobal("fetch", async () => new Response("{}", { status: 429 }));
    const ask = async () => (await GET(new NextRequest(`http://portal/api/contact/${id}`), { params: Promise.resolve({ id }) })).json();
    expect(await ask()).toEqual({ error: "rate_limited", signedIn: false });
    session.token = "token";
    expect(await ask()).toEqual({ error: "rate_limited", signedIn: true });
  });

  it("asks for the number of a project where the API keeps it", async () => {
    const api = vi.fn(async (_url: string) => new Response("{}", { status: 200 }));
    vi.stubGlobal("fetch", api);
    const ask = (project: string) => getProject(new NextRequest("http://portal/api/contact/project/x"), { params: Promise.resolve({ id: project }) });
    expect((await ask(id)).headers.get("Cache-Control")).toBe("no-store");
    expect(api.mock.calls[0]![0]).toMatch(new RegExp(`/api/market/public/offplan/${id}/contact$`));
    expect((await ask("../listings")).status).toBe(404);
    expect(api).toHaveBeenCalledTimes(1);
  });

  it("asks for the number of a contractor where the API keeps it (ADR-0329)", async () => {
    const api = vi.fn(async (_url: string) => new Response('{"phoneNumber":"+963112223344"}', { status: 200 }));
    vi.stubGlobal("fetch", api);
    const answer = await getContractor(new NextRequest("http://portal/api/contact/contractor/x"), { params: Promise.resolve({ id }) });
    expect(await answer.json()).toEqual({ phoneNumber: "+963112223344" });
    expect(api.mock.calls[0]![0]).toMatch(new RegExp(`/api/market/public/contractors/${id}/contact$`));
  });

  it("sends only the address for a visitor", async () => {
    expect(await sentHeaders()).toEqual({ Accept: "application/json", "X-Forwarded-For": "10.1.2.3" });
  });
});
