import { label } from "./labels";
import type { ModerationReview } from "./reviewReports";
import { listingStatusLabels } from "./status";

/** An agency or a contractor profile of an account. */
export interface PublisherPage {
  id: string;
  name: string;
  isVisible: boolean;
  isWaiting: boolean;
  isSuspended: boolean;
}

export interface StoppedPublisher {
  userId: string;
  email: string | null;
  stoppedAt: string;
  reason: string;
}

/** GET /api/moderation/publishers/stopped */
export interface StoppedPublishers {
  items: StoppedPublisher[];
  reusedNumbers: { userId: string; email: string | null; stoppedUserId: string; stoppedEmail: string | null }[];
}

/** What an account has published, as moderators see it (ADR-0310). */
export interface Publisher {
  userId: string;
  email: string;
  createdAt: string;
  listingCounts: Record<string, number>;
  /** The latest ones. */
  listings: { listingId: string; headline: string | null; status: string }[];
  agency: PublisherPage | null;
  contractor: PublisherPage | null;
  stop: { stoppedAt: string; reason: string } | null;
  /** How many listings the stop took down and could bring back as they were (ADR-0321). */
  restorable: number;
  /** How many reviews it wrote, which nobody sees while it is stopped (ADR-0322). */
  reviews: number;
  /** The latest of them (ADR-0323). */
  latestReviews: ModerationReview[];
  isModerator: boolean;
  /** Stopped accounts that had its number, until a moderator says that it is somebody else (ADR-0311). */
  sameNumber: StoppedPublisher[];
}

export const publisherPageState = (page: PublisherPage): string =>
  page.isSuspended ? "موقوف" : page.isWaiting ? "بانتظار الموافقة" : page.isVisible ? "يظهر للزوار" : "لا يظهر للزوار";

/** «منشور: 3، موقوف: 1», the largest first. */
export const listingCountsText = (counts: Record<string, number>): string =>
  Object.entries(counts)
    .sort(([, a], [, b]) => b - a)
    .map(([status, count]) => `${label(listingStatusLabels, status)}: ${count}`)
    .join("، ");

/** What a stop takes down now, so that nobody presses the button without knowing. */
export function takenDown({ listingCounts, agency, contractor, reviews }: Publisher): string[] {
  const shown = (listingCounts.Published ?? 0) + (listingCounts.Paused ?? 0);
  const waiting = listingCounts.PendingReview ?? 0;
  return [
    shown > 0 ? `إعلانات منشورة أو متوقفة مؤقتاً، عددها ${shown}: تصبح موقوفة.` : null,
    waiting > 0 ? `إعلانات تنتظر الموافقة، عددها ${waiting}: تعود مسودات.` : null,
    agency && !agency.isSuspended ? "المكتب: يختفي مع مشاريعه، ويفقد شارة التوثيق." : null,
    contractor?.isVisible ? "ملف المقاول: يختفي." : contractor?.isWaiting ? "ملف المقاول: يعود مسودة." : null,
    reviews > 0 ? `تقييمات كتبها، عددها ${reviews}: لا تظهر ولا تُحسب ما دام موقوفاً.` : null,
  ].filter((line) => line !== null);
}
