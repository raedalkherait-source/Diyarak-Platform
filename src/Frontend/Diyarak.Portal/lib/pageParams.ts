/**
 * The first value of each parameter in a page's address. Next.js hands over a list when a name is
 * repeated ("?q=a&q=b"), whatever the page's type says, and text functions then fail (ADR-0161).
 */
export async function firstParams<T extends Record<string, string | undefined>>(searchParams: Promise<T>): Promise<T> {
  const params: Record<string, string | string[] | undefined> = await searchParams;
  return Object.fromEntries(
    Object.entries(params).map(([name, value]) => [name, Array.isArray(value) ? value[0] : value]),
  ) as T;
}

/**
 * The text that belongs to a word from the address. A plain lookup also finds what every object
 * has, such as "constructor", which a page cannot show (ADR-0161).
 */
export function textFor<T>(texts: Readonly<Record<string, T>>, word: string | undefined): T | undefined {
  return word !== undefined && Object.hasOwn(texts, word) ? texts[word] : undefined;
}

/** The page of the reviews in the address of an agency or a contractor. The API shows no more than these. */
export function reviewsPage(value: string | undefined): number {
  const page = Number(value ?? "1");
  return Number.isInteger(page) && page >= 1 && page <= 1000 ? page : 1;
}
