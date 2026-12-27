import { beforeEach, describe, expect, it, vi } from "vitest";
import { readValues } from "@/lib/listingForm";
import { tokenSubject } from "@/lib/sessionCookies";
import { forgetUnsent, keepUnsent, mayBeSaved, readUnsent, unsentWasAnswered } from "@/lib/unsentListing";

const store = new Map<string, string>();
const ids = { propertyId: "p", listingId: "l" };
const typed = (fields: Record<string, string>) => {
  const form = new FormData();
  for (const [name, value] of Object.entries({ publishingRole: "Owner", priceMode: "known", priceCurrency: "USD", allowCalls: "on", ...fields })) form.append(name, value);
  return readValues(form);
};

beforeEach(() => {
  store.clear();
  vi.stubGlobal("sessionStorage", {
    getItem: (key: string) => store.get(key) ?? null,
    setItem: (key: string, value: string) => store.set(key, value),
    removeItem: (key: string) => store.delete(key),
  });
});

describe("a new listing that is not saved yet", () => {
  it("comes back with its ids, so that sending it again adds no second one", () => {
    keepUnsent({ owner: "me", ids, values: typed({ headline: "شقة", features: "Elevator" }) });
    expect(readUnsent("me")).toMatchObject({ ids, values: { headline: "شقة", features: ["Elevator"] } });
  });

  it("is not kept while nothing has been typed", () => {
    keepUnsent({ owner: "me", ids, values: typed({}) });
    expect(store.size).toBe(0);
  });

  it("may be saved after one lost answer, and only as it was sent", () => {
    const unsent = { owner: "me", ids, values: typed({ headline: "شقة" }) };
    keepUnsent(unsent);
    expect(mayBeSaved(readUnsent("me"))).toBe(false);
    keepUnsent(unsent, true);
    keepUnsent(unsent);
    expect(mayBeSaved(readUnsent("me"))).toBe(true);
    keepUnsent({ ...unsent, values: typed({ headline: "بيت" }) });
    expect(mayBeSaved(readUnsent("me"))).toBe(false);
    // The second time may not have arrived, and the first one is saved.
    keepUnsent({ ...unsent, values: typed({ headline: "بيت" }) }, true);
    expect(mayBeSaved(readUnsent("me"))).toBe(false);
    unsentWasAnswered();
    keepUnsent(unsent, true);
    expect(mayBeSaved(readUnsent("me"))).toBe(true);
  });

  it("is removed for the next person at the same computer", () => {
    keepUnsent({ owner: "me", ids, values: typed({ city: "حلب" }) });
    expect(readUnsent("somebody else")).toBeNull();
    expect(store.size).toBe(0);
  });

  it("is forgotten once it is saved, and not because of another listing", () => {
    keepUnsent({ owner: "me", ids, values: typed({ city: "حلب" }) });
    forgetUnsent("another");
    expect(readUnsent("me")).not.toBeNull();
    forgetUnsent("l");
    expect(readUnsent("me")).toBeNull();
  });

  it("does not stop the form when the browser stores nothing or holds something else", () => {
    store.set("diyarak_new_listing", "{");
    expect(readUnsent("me")).toBeNull();
    vi.stubGlobal("sessionStorage", undefined);
    keepUnsent({ owner: "me", ids, values: typed({ city: "حلب" }) });
    forgetUnsent();
    expect(readUnsent("me")).toBeNull();
  });

  it("knows whose session it is", () => {
    expect(tokenSubject(`x.${btoa(JSON.stringify({ sub: "me" }))}.y`)).toBe("me");
    expect(tokenSubject("x")).toBeNull();
  });
});
