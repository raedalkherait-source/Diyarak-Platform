import { beforeEach, describe, expect, it, vi } from "vitest";
import { listingEditValues, readValues } from "@/lib/listingForm";
import { differs, forgetEdits, keepEdits, offerSave, readEdits, readFields, saveEdits, wasSent } from "@/lib/unsavedEdits";

const store = new Map<string, string>();
const saved = { city: "حلب", totalRooms: "", features: ["Elevator", "Garden"] };

beforeEach(() => {
  store.clear();
  vi.stubGlobal("sessionStorage", {
    getItem: (key: string) => store.get(key) ?? null,
    setItem: (key: string, value: string) => store.set(key, value),
    removeItem: (key: string) => store.delete(key),
  });
});

describe("edits that are not saved yet", () => {
  it("come back for the same form of the same listing", () => {
    keepEdits("l", "property", saved, { ...saved, totalRooms: "4" });
    expect(readEdits("l", "property", saved)).toMatchObject({ totalRooms: "4" });
    expect(readEdits("l", "edit", saved)).toBeNull();
    expect(readEdits("other", "property", saved)).toBeNull();
  });

  it("are not kept when everything is as saved, in whatever order", () => {
    keepEdits("l", "property", saved, { ...saved, totalRooms: "4" });
    keepEdits("l", "property", saved, { ...saved, features: ["Garden", "Elevator"], headline: "" });
    expect(store.size).toBe(0);
  });

  it("are dropped when something else was saved since", () => {
    keepEdits("l", "property", saved, { ...saved, totalRooms: "4" });
    expect(readEdits("l", "property", { ...saved, city: "حمص" })).toBeNull();
    expect(store.size).toBe(0);
  });

  it("say whether they were sent, until something else is typed (ADR-0267)", () => {
    const typed = { ...saved, totalRooms: "4" };
    keepEdits("l", "review", saved, typed);
    expect(wasSent("l", "review")).toBe(false);
    keepEdits("l", "review", saved, typed, true);
    keepEdits("l", "review", saved, typed);
    expect(wasSent("l", "review")).toBe(true);
    keepEdits("l", "review", saved, { ...saved, totalRooms: "5" });
    expect(wasSent("l", "review")).toBe(false);
  });

  it("are read from any form, without what React adds to it (ADR-0267)", () => {
    const form = new FormData();
    form.set("$ACTION_ID_1", "");
    form.set("rating", "4");
    form.set("file", new File([], "a"));
    expect(readFields(form)).toEqual({ rating: "4" });
  });

  it("are forgotten once saved", () => {
    keepEdits("l", "property", saved, { ...saved, totalRooms: "4" });
    forgetEdits("l", "property");
    expect(readEdits("l", "property", saved)).toBeNull();
  });
});

describe("a listing's form that nobody touched", () => {
  const form = (fields: Record<string, string>) => {
    const data = new FormData();
    for (const [name, value] of Object.entries(fields)) data.append(name, value);
    return readValues(data);
  };
  const context = { publishingRole: "Owner", transactionIntent: "Sell" };

  it("counts as unchanged with a price and without one", () => {
    const sent = { ...context, headline: "شقة", description: "مع مصعد\r\nوشرفة", availableFromDate: "2027-03-01", allowCalls: "on" };
    const listing = { context, headline: "شقة", description: "مع مصعد\nوشرفة", availableFromDate: "2027-03-01", contact: { allowCalls: true, allowWhatsApp: false } };
    const priced = listingEditValues({ ...listing, price: { isOnRequest: false, amount: 45000, currency: "USD", rentPeriod: null } });
    expect(differs(priced, form({ ...sent, priceMode: "known", priceAmount: "45000", priceCurrency: "USD" }))).toBe(false);
    expect(differs(priced, form({ ...sent, priceMode: "onRequest" }))).toBe(true);
    const onRequest = listingEditValues({ ...listing, price: { isOnRequest: true, amount: null, currency: null, rentPeriod: null } });
    expect(differs(onRequest, form({ ...sent, priceMode: "onRequest" }))).toBe(false);
  });
});

describe("saving before publishing", () => {
  it("asks the form that is on the page, and needs none", async () => {
    const nothing = { result: "saved" };
    expect(await saveEdits("l", "edit")).toEqual(nothing);
    const takeBack = offerSave("l", "edit", async () => ({ result: "refused" }));
    expect(await saveEdits("l", "edit")).toEqual({ result: "refused" });
    expect(await saveEdits("l", "property")).toEqual(nothing);
    takeBack();
    expect(await saveEdits("l", "edit")).toEqual(nothing);
  });
});
