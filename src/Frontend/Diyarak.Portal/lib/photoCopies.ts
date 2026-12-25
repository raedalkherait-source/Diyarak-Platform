/** A photo as pages show it: resized, or the original when it could not be. */
export interface PhotoCopy {
  bytes: Uint8Array<ArrayBuffer>;
  contentType: string;
}

/** Enough for about a thousand copies at phone widths. Past it the photos used longest ago are dropped. */
export const maximumKeptBytes = 64 * 1024 * 1024;

/** Resized copies are smaller. An original that could not be resized is not kept. */
const maximumCopyBytes = 1024 * 1024;

const unusedLifetimeMs = 60 * 60 * 1000;

interface KeptPhoto {
  copies: Map<string, PhotoCopy>;
  usedAt: number;
}

// Used longest ago first.
const kept = new Map<string, KeptPhoto>();
let keptBytes = 0;

/** Copies on their way, so that visitors who ask for the same one at once share one resize. */
const making = new Map<string, Promise<PhotoCopy | null>>();

/**
 * The kept copy of a photo in this size, or the one `make` returns. Copies stay in memory and are
 * never written to disk, so nothing is left of a photo that is no longer public (ADR-0112).
 */
export async function photoCopy(photo: string, size: string, make: () => Promise<PhotoCopy | null>): Promise<PhotoCopy | null> {
  const copy = use(photo)?.copies.get(size);
  if (copy) return copy;

  const key = `${photo}?${size}`;
  let made = making.get(key);
  if (!made) {
    made = make()
      .then((result) => {
        if (result) keep(photo, size, result);
        return result;
      })
      .finally(() => making.delete(key));
    making.set(key, made);
  }
  return made;
}

/** Forgets every size of a photo. */
export function dropPhotoCopies(photo: string): void {
  for (const copy of kept.get(photo)?.copies.values() ?? []) keptBytes -= copy.bytes.byteLength;
  kept.delete(photo);
}

function use(photo: string): KeptPhoto | undefined {
  const entry = kept.get(photo);
  if (!entry) return undefined;
  entry.usedAt = performance.now();
  kept.delete(photo);
  kept.set(photo, entry);
  return entry;
}

function keep(photo: string, size: string, copy: PhotoCopy): void {
  if (copy.bytes.byteLength > maximumCopyBytes) return;
  if (!kept.has(photo)) kept.set(photo, { copies: new Map(), usedAt: 0 });
  const entry = use(photo)!;
  entry.copies.set(size, copy);
  keptBytes += copy.bytes.byteLength;

  for (const [oldest, { usedAt }] of kept) {
    if (keptBytes <= maximumKeptBytes && entry.usedAt - usedAt < unusedLifetimeMs) break;
    dropPhotoCopies(oldest);
  }
}
