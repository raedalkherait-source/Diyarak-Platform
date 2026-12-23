export const listingStatusLabels: Record<string, string> = {
  Draft: "مسودة",
  Published: "منشور",
  Paused: "متوقف مؤقتاً",
  Closed: "منتهي",
  Suspended: "موقوف من الإدارة",
};

export const closureReasonLabels: Record<string, string> = {
  Sold: "تم البيع",
  Rented: "تم التأجير",
  Withdrawn: "سُحب الإعلان",
};

/**
 * The status badge an owner sees: why a closed listing ended, and whether a suspended one is
 * waiting for the moderators' review the owner asked for (ADR-0093).
 */
export function ownerListingStatusLabel(listing: {
  status: string;
  closureReason: string | null;
  reviewRequestedAt?: string | null;
}): string {
  if (listing.closureReason) return closureReasonLabels[listing.closureReason] ?? listing.closureReason;
  if (listing.status === "Suspended" && listing.reviewRequestedAt) return "موقوف · بانتظار المراجعة";
  return listingStatusLabels[listing.status] ?? listing.status;
}
