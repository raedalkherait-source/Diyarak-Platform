import { formatHours, formatPrice } from "./format";
import { isExpired, needsConfirmationSoon } from "./listingExpiry";
import type { ManagementListing } from "./managementApi";
import { textFor } from "./pageParams";
import { priceChange } from "./priceChange";
import { closureReasonLabels } from "./status";
import type { ListingPrice } from "./types";

/** What the bell on the account page shows. */
export interface Notification {
  /** Tells what was read already. News of the same thing needs an id of its own (ADR-0257). */
  id: string;
  title: string;
  message: string;
  href: string;
}

/** The fields of `/api/market/saved-searches` that the bell needs. */
export interface SearchNews {
  searchId: string;
  name: string;
  lastSeenAt: string;
  newListingCount: number;
  newListingCountCapped: boolean;
}

export interface ReviewNewsItem {
  reviewId: string;
  subjectType: string;
  subjectId: string;
  subjectName: string;
  rating: number;
  at: string;
}

/** What `/api/market/reviews/news` returns. */
export interface ReviewNews {
  received: ReviewNewsItem[];
  answers: ReviewNewsItem[];
}

/** What `/api/market/favorites/news` returns (ADR-0258). */
export interface FavoriteNews {
  priceChanges: { listingId: string; headline: string; savedPrice: ListingPrice; price: ListingPrice }[];
  ended: { listingId: string; headline: string; reason: "Sold" | "Rented" }[];
}

/** What `/api/market/payments/news` returns (ADR-0275). */
export interface FeaturedNews {
  items: { listingId: string; headline: string | null; featuredUntil: string }[];
}

/** What `/api/market/decisions/news` returns (ADR-0276). */
export interface DecisionNews {
  items: { id: string; action: string; pageId: string; name: string | null; featuredHoursReturned: number | null }[];
}

/** What `/api/market/listings?status=AwaitingConfirmation` returns (ADR-0163). */
export interface WaitingListings {
  items: Pick<ManagementListing, "listingId" | "status" | "headline" | "confirmedAt" | "confirmBy" | "expiredAt">[];
  total: number;
}

/** What `/api/market/quota` returns. */
export interface QuotaInfo {
  quota: number;
  activeListings: number;
  remaining: number;
  activePackage: { packageId: string; listingQuota: number; expiresAt: string } | null;
  /** Set while moderators let the account publish nothing (ADR-0310). */
  publishingStop: { stoppedAt: string; reason: string } | null;
}

/** Said when the package ends within a week; its owner gets an email then too (ADR-0163). */
export function packageEndsSoon(quota: QuotaInfo | null, now: Date): boolean {
  return quota?.activePackage ? Date.parse(quota.activePackage.expiresAt) - now.getTime() <= 7 * 86_400_000 : false;
}

/** One listing by its name, more of them by their number, as in the email (ADR-0278). */
function waitingFrom({ items, total }: WaitingListings, now: Date): Notification[] {
  const waiting = items.filter((listing) => isExpired(listing) || needsConfirmationSoon(listing, now));
  // Not when to confirm by, which can move with each day.
  const since = ({ expiredAt, confirmedAt }: WaitingListings["items"][number]) => expiredAt ?? confirmedAt ?? "";
  if (waiting.length === 0) return [];
  if (waiting.length > 1) return [{
    id: `waiting-${waiting.map(since).sort().at(-1)}`,
    title: "إعلانات تنتظر تأكيدك",
    // What does not wait on this page of the list does not wait on the next either: expiry is off.
    message: `عددها: ${waiting.length === items.length ? total : waiting.length}. أكّد أنها ما زالت متاحة ليراها الزوار.`,
    href: "/my?status=AwaitingConfirmation#list",
  }];
  const listing = waiting[0]!;
  return [{
    id: `waiting-${listing.listingId}-${since(listing)}`,
    title: listing.headline ?? "بدون عنوان",
    message: isExpired(listing)
      ? "أوقفنا عرضه مؤقتاً لأنك لم تؤكد أنه ما زال متاحاً. أعد تفعيله إن كان متاحاً."
      : `هل ما زال متاحاً؟ أكّد ذلك قبل ${dayFormat.format(new Date(listing.confirmBy!))}، وإلا أوقفنا عرضه مؤقتاً.`,
    href: `/my/listings/${listing.listingId}`,
  }];
}

/** Said under the name of the listing, project, agency or profile. The reasons are on its page. */
export const decisionTexts: Record<string, string> = {
  listingSuspended: "أوقفت الإدارة إعلانك. السبب وطلب المراجعة في صفحة الإعلان.",
  listingKeptSuspended: "راجعت الإدارة إعلانك وأبقته موقوفاً. الملاحظة الجديدة في صفحة الإعلان.",
  listingReinstated: "راجعت الإدارة إعلانك وأعادت نشره.",
  listingApproved: "وافقت الإدارة على إعلانك، ويظهر الآن للزوار.",
  listingRejected: "لم توافق الإدارة على نشر إعلانك. السبب في صفحة الإعلان.",
  paymentConfirmed: "أكّدت الإدارة دفعتك وفعّلت تمييز إعلانك.",
  paymentRejected: "لم تؤكد الإدارة دفعتك لتمييز إعلانك. السبب في صفحة الإعلان.",
  projectSuspended: "أوقفت الإدارة مشروعك. السبب وطلب المراجعة في صفحة مشاريعك.",
  projectKeptSuspended: "راجعت الإدارة مشروعك وأبقته موقوفاً. السبب الجديد في صفحة مشاريعك.",
  projectReinstated: "راجعت الإدارة مشروعك وأعادت نشره.",
  projectApproved: "وافقت الإدارة على مشروعك، ويظهر الآن للزوار.",
  projectRejected: "لم توافق الإدارة على نشر مشروعك. السبب في صفحة مشاريعك.",
  contractorSuspended: "أوقفت الإدارة ملفك في دليل المقاولين. السبب وطلب المراجعة في صفحة ملفك.",
  contractorKeptSuspended: "راجعت الإدارة ملفك وأبقته موقوفاً. السبب الجديد في صفحة ملفك.",
  contractorReinstated: "راجعت الإدارة ملفك وأعادت نشره في دليل المقاولين.",
  contractorApproved: "وافقت الإدارة على ملفك ونشرته في دليل المقاولين.",
  contractorRejected: "لم توافق الإدارة على نشر ملفك في دليل المقاولين. السبب في صفحة ملفك.",
  agencySuspended: "أوقفت الإدارة صفحة مكتبك. السبب وطلب المراجعة في صفحة مكتبك.",
  agencyKeptSuspended: "راجعت الإدارة مكتبك وأبقته موقوفاً. السبب الجديد في صفحة مكتبك.",
  agencyReinstated: "راجعت الإدارة مكتبك وأعادت إظهاره في الموقع.",
  agencyApproved: "وافقت الإدارة على اسم مكتبك، ويظهر الآن للزوار.",
  agencyVerified: "وثّقت الإدارة مكتبك، وتظهر علامة التوثيق على صفحته وإعلاناته.",
  agencyRejected: "لم توافق الإدارة على توثيق مكتبك. السبب وإعادة الطلب في صفحة مكتبك.",
  agencyPackageAssigned: "فعّلت الإدارة باقة جديدة لمكتبك. تفاصيلها في صفحة إعلاناتك.",
  agencyPackageRevoked: "ألغت الإدارة إحدى باقات مكتبك. حصتك الحالية في صفحة إعلاناتك.",
};

function decisionHref(action: string, pageId: string): string {
  if (action.startsWith("agencyPackage")) return "/my";
  if (action.startsWith("agency")) return "/my/agency";
  if (action.startsWith("project")) return "/my/projects";
  if (action.startsWith("contractor")) return "/my/contractor";
  return `/my/listings/${pageId}${action.startsWith("payment") ? "#feature" : ""}`;
}

const dayFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { weekday: "long", day: "numeric", month: "long", timeZone: "Asia/Damascus" });

const pageOf = ({ subjectType, subjectId }: ReviewNewsItem) => `/${subjectType === "Agency" ? "agencies" : "contractors"}/${subjectId}#reviews`;

export function notificationsFrom(searches: SearchNews[], reviews: ReviewNews, favorites: FavoriteNews, featured: FeaturedNews, decisions: DecisionNews, waiting: WaitingListings, quota: QuotaInfo | null, now: Date): Notification[] {
  return [
    // First what waits for the owner.
    ...waitingFrom(waiting, now),
    ...(quota?.activePackage && packageEndsSoon(quota, now) ? [{
      id: `package-${quota.activePackage.packageId}-${quota.activePackage.expiresAt}`,
      title: "باقة مكتبك تنتهي قريباً",
      message: `تنتهي ${dayFormat.format(new Date(quota.activePackage.expiresAt))}. لتجديدها تواصل معنا قبل ذلك.`,
      href: "/contact",
    }] : []),
    // An older portal beside a newer API may not know a decision yet: it says nothing then.
    ...decisions.items.flatMap(({ id, action, pageId, name, featuredHoursReturned }) => {
      const text = textFor(decisionTexts, action);
      if (!text) return [];
      const returned = featuredHoursReturned ? ` أعدنا إليه ما ضاع من مدة تمييزه: ${formatHours(featuredHoursReturned)}.` : "";
      return [{ id: `decision-${id}`, title: name ?? "بدون عنوان", message: text + returned, href: decisionHref(action, pageId) }];
    }),
    ...featured.items.map(({ listingId, headline, featuredUntil }) => {
      const ended = Date.parse(featuredUntil) <= now.getTime();
      return {
        // The end is news of its own, also for somebody who read that it was near.
        id: `featured-${listingId}-${featuredUntil}-${ended ? "ended" : "ending"}`,
        title: headline ?? "إعلانك المميز",
        message: ended
          ? "انتهت مدة تمييزه، فلم يعد يظهر أولاً في النتائج. ميّزه من جديد إن أردت."
          : `تنتهي مدة تمييزه ${dayFormat.format(new Date(featuredUntil))}. مدّدها قبل ذلك ليبقى أولاً في النتائج.`,
        href: `/my/listings/${listingId}#feature`,
      };
    }),
    ...reviews.received.map((item) => ({
      id: `review-${item.reviewId}`,
      title: `تقييم جديد: ${item.rating} من 5`,
      message: `عن ${item.subjectName}. اقرأه ورُدّ عليه.`,
      href: pageOf(item),
    })),
    ...reviews.answers.map((item) => ({
      id: `answer-${item.reviewId}-${item.at}`,
      title: "رد على تقييمك",
      message: `من ${item.subjectName}`,
      href: pageOf(item),
    })),
    ...favorites.priceChanges.map(({ listingId, headline, savedPrice, price }) => ({
      id: `price-${listingId}-${price.amount}-${price.currency}-${price.rentPeriod}`,
      title: headline,
      message: `${priceChange(savedPrice, price).text}. السعر الآن: ${formatPrice(price)}`,
      href: `/listings/${listingId}`,
    })),
    ...favorites.ended.map(({ listingId, headline, reason }) => ({
      id: `ended-${listingId}`,
      title: headline,
      message: `إعلان حفظته: ${closureReasonLabels[reason]}`,
      href: `/listings/${listingId}`,
    })),
    ...searches.filter((search) => search.newListingCount > 0).map((search) => ({
      id: `search-${search.searchId}-${search.lastSeenAt}-${search.newListingCount}`,
      title: search.name,
      message: `إعلانات جديدة: ${search.newListingCount}${search.newListingCountCapped ? "+" : ""}`,
      href: "/my/searches",
    })),
  ];
}
