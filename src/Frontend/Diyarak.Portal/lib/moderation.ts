export const reportReasonLabels: Record<string, string> = {
  FraudOrScam: "احتيال أو نصب",
  IncorrectInformation: "معلومات غير صحيحة",
  AlreadySoldOrRented: "العقار مباع أو مؤجّر",
  Duplicate: "إعلان مكرر",
  InappropriateContent: "محتوى غير لائق",
  Other: "سبب آخر",
};

/** Arabic labels for the moderation log actions (API values are camelCase). */
export const moderationLogActionLabels: Record<string, string> = {
  listingSuspended: "إيقاف إعلان",
  listingReinstated: "إعادة نشر إعلان",
  listingReportsDismissed: "رفض بلاغات إعلان",
  agencyVerified: "توثيق مكتب",
  agencyRejected: "رفض توثيق مكتب",
  agencyPackageAssigned: "منح باقة لمكتب",
  agencyPackageRevoked: "إلغاء باقة مكتب",
  paymentConfirmed: "تأكيد دفعة",
  paymentRejected: "رفض دفعة",
};

export type ModerationLogSubjectType = "listing" | "agency" | "paymentOrder";

/** Where a log entry's subject can be opened; payments have no public page. */
export function moderationLogSubjectHref(subjectType: string, subjectId: string): string | null {
  if (subjectType === "listing") return `/listings/${subjectId}`;
  if (subjectType === "agency") return `/agencies/${subjectId}`;
  return null;
}

export const moderationLogSubjectLabels: Record<string, string> = {
  listing: "الإعلان",
  agency: "المكتب",
  paymentOrder: "طلب الدفع",
};

const detailLabels: Record<string, string> = {
  resolvedReports: "بلاغات أُغلقت",
  packageId: "الباقة",
  listingQuota: "حد الإعلانات",
  durationDays: "المدة بالأيام",
  listingId: "الإعلان",
  product: "المنتج",
  amount: "المبلغ",
};

/** Splits "key=value; key=value" details into labelled parts; unknown keys keep their name. */
export function parseModerationDetails(details: string | null): { key: string; label: string; value: string }[] {
  if (!details) return [];
  return details
    .split(";")
    .map((part) => part.trim())
    .filter((part) => part.length > 0)
    .map((part) => {
      const separator = part.indexOf("=");
      const key = separator > 0 ? part.slice(0, separator).trim() : part;
      const value = separator > 0 ? part.slice(separator + 1).trim() : "";
      return { key, label: detailLabels[key] ?? key, value };
    });
}

/** The page query string as a log page number: 1 to 200, anything else is page 1. */
export function moderationLogPage(value: string | undefined): number {
  const page = Number(value ?? "1");
  return Number.isInteger(page) && page >= 1 && page <= 200 ? page : 1;
}

const uuidPattern = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

/** A UUID as its first 8 characters, enough to tell entries apart; other values are unchanged. */
export function shortenId(value: string): string {
  return uuidPattern.test(value) ? value.slice(0, 8) : value;
}
