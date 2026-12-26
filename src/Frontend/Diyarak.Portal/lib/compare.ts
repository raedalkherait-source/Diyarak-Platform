export interface Compared<Listing> {
  listings: Listing[];
  /** Headlines of listings that are no longer public. */
  gone: string[];
  /** How many could not be loaded this time. */
  failed: number;
}

/** Loads the listings to compare, and keeps apart those that are gone and those that did not load (ADR-0145). */
export async function loadCompared<Listing>(items: { id: string; headline: string }[]): Promise<Compared<Listing>> {
  const compared: Compared<Listing> = { listings: [], gone: [], failed: 0 };
  const answers = await Promise.all(
    items.map(async (item) => {
      try {
        const response = await fetch(`/api/listings/${encodeURIComponent(item.id)}`);
        if (response.status === 404) return "gone";
        return response.ok ? { listing: (await response.json()) as Listing } : "failed";
      } catch {
        return "failed";
      }
    }),
  );

  answers.forEach((answer, index) => {
    if (answer === "gone") compared.gone.push(items[index]!.headline);
    else if (answer === "failed") compared.failed += 1;
    else compared.listings.push(answer.listing);
  });
  return compared;
}
