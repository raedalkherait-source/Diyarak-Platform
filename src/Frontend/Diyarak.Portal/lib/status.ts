import { label } from "./labels";

export const listingStatusLabels: Record<string, string> = {
  Draft: "مسودة",
  Published: "منشور",
  Paused: "متوقف مؤقتاً",
  Closed: "منتهي",
  Suspended: "موقوف من الإدارة",
  PendingReview: "بانتظار موافقة الإدارة",
};

export const closureReasonLabels: Record<string, string> = {
  Sold: "تم البيع",
  Rented: "تم التأجير",
  Withdrawn: "سُحب الإعلان",
};

/**
 * The status badge an owner sees: why a closed listing ended, whether a suspended one is waiting
 * for the moderators' review the owner asked for (ADR-0093), whether moderators refused to
 * publish a draft (ADR-0108), and whether a paused listing was paused because nobody confirmed it
 * (ADR-0110).
 */
export function ownerListingStatusLabel(listing: {
  status: string;
  closureReason: string | null;
  reviewRequestedAt?: string | null;
  moderationNote?: string | null;
  expiredAt?: string | null;
}): string {
  if (listing.closureReason) return label(closureReasonLabels, listing.closureReason);
  if (listing.status === "Suspended" && listing.reviewRequestedAt) return "موقوف · بانتظار المراجعة";
  if (listing.status === "Draft" && listing.moderationNote) return "مسودة · لم توافق الإدارة على نشرها";
  if (listing.status === "Paused" && listing.expiredAt) return "متوقف · بانتظار تأكيدك";
  return label(listingStatusLabels, listing.status);
}
