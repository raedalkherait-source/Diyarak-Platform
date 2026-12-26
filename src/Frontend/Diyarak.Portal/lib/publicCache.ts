import { revalidateTag } from "next/cache";

/**
 * Answers of the public API, kept in memory for 30 seconds and shared by all visitors (ADR-0111).
 * An answer is never served past that age, so a listing that was sold, hidden or deleted leaves
 * the public pages within 30 seconds whoever changed it, and at once when the portal did.
 *
 * Next's own fetch cache cannot promise that. It serves an expired answer once more while it asks
 * the API again, never replaces it when the new answer is a 404, and writes one copy to disk per
 * visitor address, because the forwarded address is part of its key.
 */
export const publicAnswerLifetimeMs = 30_000;

/** Enough for thousands of pages. Past it the oldest answers are dropped. */
export const maximumKeptCharacters = 32 * 1024 * 1024;

/** What an entry costs besides its text, so that a flood of unknown paths is bounded too. */
const entryOverhead = 200;

interface KeptAnswer {
  /** The body of a 200 answer, or null when the API has no such item. */
  body: string | null;
  readAt: number;
}

interface KeptAnswers {
  byPath: Map<string, KeptAnswer>;
  characters: number;
  changes: number;
}

// Next bundles pages and server actions apart, each with its own copy of this module. The answers
// live on globalThis so that a change made in an action reaches the pages.
const holder = globalThis as typeof globalThis & { [key: symbol]: KeptAnswers | undefined };
const kept = (holder[Symbol.for("diyarak.publicAnswers")] ??= { byPath: new Map(), characters: 0, changes: 0 });

/** The kept answer for this API path, or the one `read` gets now. A `read` that throws keeps nothing. */
export async function publicAnswer(path: string, read: () => Promise<string | null>): Promise<string | null> {
  const now = performance.now();
  const answer = kept.byPath.get(path);
  if (answer && now - answer.readAt < publicAnswerLifetimeMs) return answer.body;

  const changes = kept.changes;
  const body = await read();
  // Something changed while the API was answering, so this may be the answer from before it.
  if (changes === kept.changes) keep(path, { body, readAt: now });
  return body;
}

/**
 * Call after any change that public pages show: their next view reads the API again. In a server
 * action, revalidateTag also makes Next send the refreshed page back to the browser.
 */
export function refreshPublicPages(): void {
  kept.byPath.clear();
  kept.characters = 0;
  kept.changes++;
  revalidateTag("public-pages", { expire: 0 });
}

function keep(path: string, answer: KeptAnswer): void {
  drop(path);
  kept.byPath.set(path, answer);
  kept.characters += sizeOf(path, answer);
  // Oldest first, because a path that is read again moves to the end.
  for (const [oldest, { readAt }] of kept.byPath) {
    const expired = answer.readAt - readAt >= publicAnswerLifetimeMs;
    if (!expired && kept.characters <= maximumKeptCharacters) break;
    drop(oldest);
  }
}

function drop(path: string): void {
  const answer = kept.byPath.get(path);
  if (!answer) return;
  kept.byPath.delete(path);
  kept.characters -= sizeOf(path, answer);
}

function sizeOf(path: string, answer: KeptAnswer): number {
  return path.length + (answer.body?.length ?? 0) + entryOverhead;
}
