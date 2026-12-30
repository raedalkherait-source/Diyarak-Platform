import { describe, expect, it, vi } from "vitest";
import { typedNumber } from "@/lib/typedNumber";
import { parseListingForm } from "@/lib/listingForm";
import { pageHref, savedSearchQuery, toApiQuery, unreadNumbers } from "@/lib/search";

const publicPost = vi.fn(async (_path: string, _body: unknown) => ({ ok: false, status: 400, code: null }));
vi.mock("@/lib/managementApi", () => ({ publicPost, managementFetch: vi.fn() }));
vi.mock("@/lib/session", () => ({ setSessionTokens: vi.fn() }));
vi.mock("next/navigation", () => ({ redirect: vi.fn() }));

describe("typedNumber", () => {
  it.each([
    ["50000", "50000"],
    ["٥٠٠٠٠", "50000"],
    ["۵۰۰۰۰", "50000"],
    ["50,000", "50000"],
    ["50.000", "50000"],
    ["50 000", "50000"],
    ["50\u00a0000", "50000"],
    ["٥٠٬٠٠٠", "50000"],
    ["٥٠،٠٠٠", "50000"],
    ["1,250,000", "1250000"],
    ["1,250.75", "1250.75"],
    ["1.250,75", "1250.75"],
    ["120.5", "120.5"],
    ["120,5", "120.5"],
    ["٨٥٫٥", "85.5"],
    ["٨٥٫٥٠٠", "85.500"],
    ["0.500", "0.500"],
    [" \u200f007 ", "7"],
    ["-2", "-2"],
    ["−٢", "-2"],
    ["0", "0"],
  ])("reads %j as %s", (typed, number) => expect(typedNumber(typed)).toBe(number));

  it.each(["", "abc", "50 ألف", "1,2,3", "1,50,000", "1,250.000.5", "5-", "--5", "1e5", "50$"])("does not guess what %j is", (typed) =>
    expect(typedNumber(typed)).toBeNull(),
  );
});

describe("numbers in the search", () => {
  it("reach the API, page links and saved searches in one form", () => {
    const params = { priceMin: "٩٠٬٠٠٠", livingAreaMax: "120,5" };
    expect(toApiQuery(params).get("priceMin")).toBe("90000");
    expect(toApiQuery(params).get("livingAreaMax")).toBe("120.5");
    expect(pageHref(params, 2)).toContain("priceMin=90000");
    expect(savedSearchQuery(params)).toContain("priceMin=90000");
    expect(unreadNumbers(params)).toEqual([]);
  });

  it("are named when they cannot be read, instead of being left out silently", () => {
    const params = { priceMin: "تسعون", priceMax: " ", bedroomCountMin: "-2" };
    expect(toApiQuery(params).has("priceMin")).toBe(false);
    expect(unreadNumbers(params)).toEqual(["السعر من", "غرف النوم"]);
  });
});

it("a listing keeps the price, area and floor as they were meant", () => {
  const form = new FormData();
  for (const [name, value] of Object.entries({
    category: "Apartment", governorate: "Damascus", city: "دمشق", headline: "شقة للبيع", transactionIntent: "Sell",
    publishingRole: "Owner", priceAmount: "85,000", priceCurrency: "USD", livingArea: "١٢٠٫٥", floorNumber: "-١",
  })) form.set(name, value);
  const parsed = parseListingForm(form);
  expect(parsed).toMatchObject({
    ok: true,
    draft: { listing: { price: { amount: 85000 } }, property: { livingArea: { value: 120.5 }, floorNumber: -1 } },
  });
});

it("a sign-in code can be typed in Arabic digits", async () => {
  const { verifyCode } = await import("@/app/login/actions");
  const form = new FormData();
  form.set("code", "\u200f١٢٣ ٤٥٦");
  await verifyCode({ step: "code", email: "name@example.test" }, form);
  expect(publicPost.mock.calls[0]![1]).toMatchObject({ code: "123456" });
});
