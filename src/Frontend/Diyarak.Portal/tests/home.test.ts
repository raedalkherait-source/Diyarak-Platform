import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { PublicListing } from "@/lib/types";

vi.mock("server-only", () => ({}));
vi.mock("@/components/ListingCard", () => ({ ListingCard: ({ listing }: { listing: PublicListing }) => createElement("article", null, listing.listingId) }));
vi.mock("@/components/SearchHistory", () => ({ SearchHistory: () => null }));

const answers = vi.hoisted(() => ({ only: [] as string[] | Error, mixed: [] as string[] | Error, asked: [] as string[] }));
vi.mock("@/lib/api", () => {
  class ApiUnavailableError extends Error {}
  return {
    ApiUnavailableError,
    searchListings: async (query: URLSearchParams) => {
      answers.asked.push(query.toString());
      const answer = answers[query.get("featured") as "only" | "mixed"];
      if (answer instanceof Error) throw new ApiUnavailableError();
      return { items: answer.slice(0, Number(query.get("pageSize"))).map((listingId) => ({ listingId })) };
    },
  };
});

const { default: HomePage } = await import("@/app/(home)/page");
const many = (name: string, count: number) => Array.from({ length: count }, (_, i) => `${name}${i + 1}`);
const cards = async () => {
  const page = renderToStaticMarkup(await HomePage());
  const [above, below] = page.split("أحدث الإعلانات</h2>");
  const names = (html = "") => [...html.matchAll(/<article>(\w+)</g)].map(([, name]) => name);
  return { page, featured: names(above), latest: below === undefined ? null : names(below) };
};

describe("the listings on the home page (ADR-0213)", () => {
  beforeEach(() => Object.assign(answers, { only: [], mixed: [], asked: [] }));

  it("shows new listings below the featured ones, however many are featured", async () => {
    answers.only = many("paid", 20);
    answers.mixed = ["new1", "paid1", "paid2", "new2", "paid3", "paid4", ...many("older", 10)];
    const { featured, latest } = await cards();
    expect(featured).toEqual(many("paid", 4));
    expect(latest).toEqual(["new1", "new2", ...many("older", 6)]);
  });

  it("keeps a new featured listing that found no place above", async () => {
    answers.only = many("paid", 5);
    answers.mixed = ["paid5", "new1"];
    expect((await cards()).latest).toEqual(["paid5", "new1"]);
  });

  it("does not say that there are no listings when all stand above", async () => {
    answers.only = answers.mixed = ["paid1"];
    const { page, latest } = await cards();
    expect(latest).toBeNull();
    expect(page).not.toContain("لا توجد إعلانات منشورة بعد");
  });

  it("invites the first publisher, and says so when the listings cannot be loaded", async () => {
    expect((await cards()).page).toContain("لا توجد إعلانات منشورة بعد");
    answers.only = answers.mixed = new Error();
    expect((await cards()).page).toContain("تعذر تحميل الإعلانات حالياً");
  });
});
