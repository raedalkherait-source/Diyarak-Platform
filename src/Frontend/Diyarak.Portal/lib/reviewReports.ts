/** A review as `/api/moderation/reviews` returns it. */
export interface ModerationReview {
  reviewId: string;
  subjectType: string;
  subjectId: string;
  subjectName: string | null;
  rating: number;
  comment: string | null;
  createdAt: string;
  /** What the owner of the reviewed profile answered (ADR-0256). */
  reply: string | null;
  authorUserId: string;
  /** Visitors do not see it then (ADR-0322). */
  authorIsStopped: boolean;
}

/** A reported review as `/api/moderation/reviews/reported` returns it (ADR-0102). */
export interface ReportedReview extends ModerationReview {
  reportCount: number;
  reports: { reportId: string; reason: string; comment: string | null; createdAt: string }[];
}

export interface ReportedReviewsResponse {
  items: ReportedReview[];
  page: number;
  hasMore: boolean;
}

/** "3 تقييمات مبلّغ عنها", or "50+ …" when the first page is full and more wait. */
export function reportedCountText(count: number, hasMore: boolean): string {
  const shown = hasMore ? `${count}+` : String(count);
  if (count === 1 && !hasMore) return "تقييم واحد مبلّغ عنه";
  if (count === 2 && !hasMore) return "تقييمان مبلّغ عنهما";
  return `${shown} ${count <= 10 && !hasMore ? "تقييمات مبلّغ عنها" : "تقييماً مبلّغاً عنه"}`;
}

/** "بلاغ واحد", "بلاغان", "3 بلاغات", "11 بلاغاً". */
export function reportCountText(count: number): string {
  if (count === 1) return "بلاغ واحد";
  if (count === 2) return "بلاغان";
  return count <= 10 ? `${count} بلاغات` : `${count} بلاغاً`;
}
