import { describe, expect, it } from "vitest";
import { governorateLabels, label } from "@/lib/labels";
import { firstParams, textFor } from "@/lib/pageParams";

describe("firstParams", () => {
  it("keeps the first value of a repeated name", async () => {
    const repeated = Promise.resolve({ q: ["a", "b"], page: "2" } as unknown as { q?: string; page?: string });
    expect(await firstParams(repeated)).toEqual({ q: "a", page: "2" });
  });
});

describe("textFor", () => {
  const texts = { saved: "حُفظ." };
  it("finds the text of a known word only", () => {
    expect(textFor(texts, "saved")).toBe("حُفظ.");
    for (const word of ["other", "constructor", "toString", "__proto__", "", undefined]) expect(textFor(texts, word)).toBeUndefined();
  });
});

describe("label", () => {
  it("shows an unknown word as it is, also one that every object has", () => {
    expect(label(governorateLabels, "Aleppo")).toBe("حلب");
    expect(label(governorateLabels, "constructor")).toBe("constructor");
  });
});
