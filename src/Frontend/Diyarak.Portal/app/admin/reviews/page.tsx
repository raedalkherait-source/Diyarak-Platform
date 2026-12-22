import type { Metadata } from "next";
import Link from "next/link";
import { removeReview } from "../actions";
import { label } from "@/lib/labels";
import { managementFetch } from "@/lib/managementApi";
import { moderationLogPage, reviewSubjectHref, reviewSubjectLabels } from "@/lib/moderation";

export const metadata: Metadata = { title: "مراجعة التقييمات", robots: { index: false } };

interface ModerationReview {
  reviewId: string;
  subjectType: string;
  subjectId: string;
  subjectName: string | null;
  rating: number;
  comment: string | null;
  createdAt: string;
}

interface ModerationReviewsResponse {
  items: ModerationReview[];
  page: number;
  hasMore: boolean;
}

type Props = { searchParams: Promise<{ page?: string }> };

const dateFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium", timeStyle: "short" });

export default async function ReviewModerationPage({ searchParams }: Props) {
  const current = moderationLogPage((await searchParams).page);
  const reviews = await managementFetch<ModerationReviewsResponse>(`/api/moderation/reviews?page=${current}`, { allowForbidden: true });

  if (!reviews.ok && reviews.status === 403) {
    return (
      <div className="container section">
        <div className="empty">هذه الصفحة مخصصة لفريق المراجعة فقط.</div>
      </div>
    );
  }

  return (
    <div className="container section narrow">
      <p className="notice"><Link href="/admin">→ العودة إلى المراجعة</Link></p>
      <h1>مراجعة التقييمات</h1>
      <p className="notice">
        كل التقييمات المنشورة، الأحدث أولاً. احذف فقط ما فيه إساءة أو معلومات شخصية أو تقييم وهمي؛ يُسجَّل الحذف وسببه في{" "}
        <Link href="/admin/log">سجل المراجعة</Link>.
      </p>

      {!reviews.ok ? <div className="form-error" role="alert">تعذّر تحميل التقييمات. حاول مرة أخرى بعد قليل.</div> : null}
      {reviews.ok && reviews.value.items.length === 0 ? <div className="empty">لا توجد تقييمات.</div> : null}

      {reviews.ok && reviews.value.items.length > 0 ? (
        <ul className="my-list" role="list">
          {reviews.value.items.map((review) => (
            <li key={review.reviewId} className="panel moderation-item">
              <div className="moderation-log-item">
                <div className="moderation-log-head">
                  <strong>
                    <span className="star-rating" role="img" aria-label={`${review.rating} من 5 نجوم`}>
                      {[1, 2, 3, 4, 5].map((star) => (
                        <span key={star} className={`star ${star <= review.rating ? "filled" : ""}`} aria-hidden="true">
                          {star <= review.rating ? "★" : "☆"}
                        </span>
                      ))}
                    </span>
                  </strong>
                  <time dateTime={review.createdAt} className="notice">{dateFormat.format(new Date(review.createdAt))}</time>
                </div>
                <p className="notice">
                  {label(reviewSubjectLabels, review.subjectType)}:{" "}
                  {review.subjectName ? (
                    <Link href={reviewSubjectHref(review.subjectType, review.subjectId)} target="_blank" rel="noopener noreferrer">
                      {review.subjectName}
                    </Link>
                  ) : (
                    "غير موجود"
                  )}
                </p>
                {review.comment ? <p className="moderation-log-note">{review.comment}</p> : <p className="notice">بدون تعليق.</p>}
              </div>
              <form action={removeReview.bind(null, review.reviewId)} className="suspend-form">
                <label className="field">
                  سبب الحذف (لا يظهر للكاتب)
                  <input name="note" required maxLength={500} />
                </label>
                <button className="button secondary danger" type="submit">حذف التقييم</button>
              </form>
            </li>
          ))}
        </ul>
      ) : null}

      {reviews.ok ? (
        <nav className="pagination" aria-label="الصفحات">
          {current > 1 ? <Link className="button secondary" href={`/admin/reviews?page=${current - 1}`}>→ الأحدث</Link> : null}
          {reviews.value.hasMore ? <Link className="button secondary" href={`/admin/reviews?page=${current + 1}`}>الأقدم ←</Link> : null}
        </nav>
      ) : null}
    </div>
  );
}
