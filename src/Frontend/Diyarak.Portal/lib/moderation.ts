import { formatAmount, formatDays, formatHours } from "@/lib/format";
import { label } from "./labels";
import { textFor } from "./pageParams";

export const reportReasonLabels: Record<string, string> = {
  FraudOrScam: "احتيال أو نصب",
  IncorrectInformation: "معلومات غير صحيحة",
  AlreadySoldOrRented: "العقار مباع أو مؤجّر",
  Duplicate: "إعلان مكرر",
  InappropriateContent: "محتوى غير لائق",
  Other: "سبب آخر",
};

/** Why a visitor reports a review; keys are the API's ReviewReportReason names. */
export const reviewReportReasonLabels: Record<string, string> = {
  Abusive: "إساءة أو شتائم",
  PersonalInformation: "معلومات شخصية مثل رقم هاتف",
  Fake: "تقييم وهمي أو ليس من عميل",
  Advertising: "إعلان أو رسائل مزعجة",
  Other: "سبب آخر",
};

/** Why a visitor reports an off-plan project; keys are the API's ProjectReportReason names. */
export const projectReportReasonLabels: Record<string, string> = {
  FraudOrScam: "احتيال أو نصب",
  IncorrectInformation: "معلومات غير صحيحة",
  Abandoned: "المشروع متوقف أو غير موجود",
  InappropriateContent: "محتوى غير لائق",
  Other: "سبب آخر",
};

/** Why a visitor reports a contractor; keys are the API's ContractorReportReason names. */
export const contractorReportReasonLabels: Record<string, string> = {
  FraudOrScam: "احتيال أو نصب",
  IncorrectInformation: "معلومات غير صحيحة",
  WrongPhone: "رقم الهاتف ليس لهذا المقاول",
  InappropriateContent: "محتوى غير لائق",
  Other: "سبب آخر",
};

/** Why a visitor reports an agency; keys are the API's AgencyReportReason names. */
export const agencyReportReasonLabels: Record<string, string> = {
  FraudOrScam: "احتيال أو نصب",
  IncorrectInformation: "معلومات غير صحيحة",
  Impersonation: "يستعمل اسم مكتب آخر",
  InappropriateContent: "محتوى غير لائق",
  Other: "سبب آخر",
};

/** Arabic labels for the moderation log actions (API values are camelCase). */
export const moderationLogActionLabels: Record<string, string> = {
  listingSuspended: "إيقاف إعلان",
  listingReinstated: "إعادة نشر إعلان",
  listingKeptSuspended: "إبقاء إعلان موقوفاً",
  listingReportsDismissed: "رفض بلاغات إعلان",
  agencyVerified: "توثيق مكتب",
  agencyRejected: "رفض توثيق مكتب",
  agencyPackageAssigned: "منح باقة لمكتب",
  agencyPackageRevoked: "إلغاء باقة مكتب",
  paymentConfirmed: "تأكيد دفعة",
  paymentRejected: "رفض دفعة",
  reviewRemoved: "حذف تقييم",
  reviewReportsDismissed: "رفض بلاغات تقييم",
  reviewReplyRemoved: "حذف رد على تقييم",
  moderatorAdded: "إضافة مشرف",
  moderatorRemoved: "إزالة مشرف",
  unusualPriceAccepted: "قبول سعر غير معتاد",
  accountTransferStarted: "بدء نقل حساب إلى بريد آخر",
  accountTransferStopped: "إيقاف نقل حساب",
  publishingStopped: "إيقاف النشر من حساب",
  publishingAllowed: "السماح لحساب بالنشر",
  publishingNumberCleared: "حساب برقم حساب موقوف: شخص آخر",
  listingApproved: "موافقة على نشر إعلان",
  listingRejected: "رفض نشر إعلان",
  projectSuspended: "إيقاف مشروع",
  projectKeptSuspended: "إبقاء مشروع موقوفاً",
  projectApproved: "الموافقة على نشر مشروع",
  projectRejected: "رفض نشر مشروع",
  projectReinstated: "إعادة نشر مشروع",
  projectReportsDismissed: "رفض بلاغات مشروع",
  contractorApproved: "الموافقة على نشر ملف مقاول",
  contractorRejected: "رفض نشر ملف مقاول",
  contractorSuspended: "إيقاف ملف مقاول",
  contractorKeptSuspended: "إبقاء ملف مقاول موقوفاً",
  contractorReinstated: "إعادة نشر ملف مقاول",
  contractorReportsDismissed: "رفض بلاغات ملف مقاول",
  supportMessageClosed: "إغلاق رسالة",
  listingChangesAccepted: "قبول تعديلات إعلان",
  projectChangesAccepted: "قبول تعديلات مشروع",
  contractorChangesAccepted: "قبول تعديلات ملف مقاول",
  agencyApproved: "الموافقة على اسم مكتب",
  agencySuspended: "إيقاف مكتب",
  agencyKeptSuspended: "إبقاء مكتب موقوفاً",
  agencyReinstated: "إعادة إظهار مكتب",
  agencyReportsDismissed: "رفض بلاغات مكتب",
};

export type ModerationLogSubjectType = "listing" | "agency" | "paymentOrder" | "review" | "moderator" | "project" | "contractor" | "supportMessage" | "account";

/** Where a log entry's subject can be opened; payments have no public page and removed reviews are gone. */
export function moderationLogSubjectHref(subjectType: string, subjectId: string): string | null {
  // The review page works in every status; a suspended listing's public page is a 404 (ADR-0091).
  if (subjectType === "listing") return `/admin/listings/${subjectId}`;
  // Moderators land on the agency's moderation page, which links to its public page.
  if (subjectType === "agency") return `/admin/agencies/${subjectId}`;
  return null;
}

export const moderationLogSubjectLabels: Record<string, string> = {
  listing: "الإعلان",
  agency: "المكتب",
  paymentOrder: "طلب الدفع",
  review: "التقييم",
  moderator: "المشرف",
  project: "المشروع",
  contractor: "المقاول",
  supportMessage: "رسالة من صفحة التواصل",
  account: "حساب",
};

const detailLabels: Record<string, string> = {
  resolvedReports: "بلاغات أُغلقت",
  listings: "إعلانات أُوقفت",
  restoredListings: "إعلانات أُعيدت",
  featuredHoursReturned: "ما أُعيد من مدة التمييز",
  packageId: "الباقة",
  listingQuota: "حد الإعلانات",
  durationDays: "المدة بالأيام",
  listingId: "الإعلان",
  product: "المنتج",
  amount: "المبلغ",
  reviewedType: "نوع المُقيَّم",
  reviewedId: "المُقيَّم",
  rating: "النجوم",
};

const detailValueLabels: Record<string, Record<string, string>> = {
  reviewedType: { agency: "مكتب", contractor: "مقاول" },
};

/** Values the API writes as codes: what was paid for, and how much. */
function detailValue(key: string, value: string): string {
  const days = key === "product" ? /^FeaturedListing(\d+)Days$/.exec(value) : null;
  if (days) return `تمييز ${formatDays(Number(days[1]))}`;
  if (key === "featuredHoursReturned") return formatHours(Number(value));
  const amount = key === "amount" ? /^(\d+(?:\.\d+)?) ([A-Z]{3})$/.exec(value) : null;
  if (amount) return formatAmount(Number(amount[1]), amount[2]!);
  return label(textFor(detailValueLabels, key) ?? {}, value);
}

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
      return { key, label: label(detailLabels, key), value: detailValue(key, value) };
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

export const reviewSubjectLabels: Record<string, string> = {
  agency: "مكتب",
  contractor: "مقاول",
};

/** The public page that shows the reviewed agency or contractor with its reviews. */
export function reviewSubjectHref(subjectType: string, subjectId: string): string {
  return subjectType === "agency" ? `/agencies/${subjectId}` : `/contractors/${subjectId}`;
}
