/** How many days ahead /my starts reminding the owner to confirm a listing (ADR-0110). */
export const confirmReminderDays = 7;

const dayMilliseconds = 86_400_000;

/**
 * Whether the owner should confirm a Published listing soon: expiry is on and its time to confirm by
 * is at most {@link confirmReminderDays} away, or already passed while it waits for the next run.
 */
export function needsConfirmationSoon(listing: { status: string; confirmBy: string | null }, now: Date): boolean {
  if (listing.status !== "Published" || !listing.confirmBy) return false;
  const confirmBy = Date.parse(listing.confirmBy);
  return Number.isFinite(confirmBy) && confirmBy - now.getTime() <= confirmReminderDays * dayMilliseconds;
}

/** Whether a listing is paused because nobody confirmed it in time, so resuming it brings it back. */
export function isExpired(listing: { status: string; expiredAt: string | null }): boolean {
  return listing.status === "Paused" && listing.expiredAt !== null;
}
