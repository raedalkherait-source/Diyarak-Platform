import { ActionForm } from "@/components/ActionForm";
import type { Metadata } from "next";
import Link from "next/link";
import { dismissReviewReports, removeReview, removeReviewReply } from "../actions";
import { label } from "@/lib/labels";
import { managementFetch } from "@/lib/managementApi";
import { moderationLogPage, reviewReportReasonLabels, reviewSubjectHref, reviewSubjectLabels } from "@/lib/moderation";
import { firstParams } from "@/lib/pageParams";
import { reportCountText, type ReportedReviewsResponse } from "@/lib/reviewReports";

export const metadata: Metadata = { title: "مراجعة التقييمات", robots: { index: false } };

interface ModerationReview {
  reviewId: string;
  subjectType: string;
  subjectId: string;
  subjectName: string | null;
  rating: number;
  comment: string | null;
  createdAt: string;
  reply: string | null;
}

interface ModerationReviewsResponse {
  items: ModerationReview[];
  page: number;
  hasMore: boolean;
}

type Props = { searchParams: Promise<{ page?: string }> };

const dateFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium", timeStyle: "short" });

type ShownReview = Pick<ModerationReview, "reviewId" | "subjectType" | "subjectId" | "subjectName" | "rating" | "comment" | "createdAt" | "reply">;

function ReviewSummary({ review }: { review: ShownReview }) {
  return (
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
      {review.reply ? (
        <div className="review-reply">
          <strong>رد صاحب الملف</strong>
          <p className="moderation-log-note">{review.reply}</p>
        </div>
      ) : null}
    </div>
  );
}

function RemoveForm({ review: { reviewId, reply } }: { review: ShownReview }) {
  return (
    <div className="review-report-actions">
      <RemoveReviewForm reviewId={reviewId} />
      {reply ? (
        <ActionForm action={removeReviewReply.bind(null, reviewId)} className="suspend-form">
          <label className="field">
            سبب حذف الرد (لا يظهر لصاحبه)
            <input name="note" required maxLength={500} />
          </label>
          <button className="button secondary danger" type="submit">حذف الرد وحده</button>
        </ActionForm>
      ) : null}
    </div>
  );
}

function RemoveReviewForm({ reviewId }: { reviewId: string }) {
  return (
    <ActionForm action={removeReview.bind(null, reviewId)} className="suspend-form">
      <label className="field">
        سبب الحذف (لا يظهر للكاتب)
        <input name="note" required maxLength={500} />
      </label>
      <button className="button secondary danger" type="submit">حذف التقييم</button>
    </ActionForm>
  );
}

export default async function ReviewModerationPage({ searchParams }: Props) {
  const current = moderationLogPage((await firstParams(searchParams)).page);
  const reviews = await managementFetch<ModerationReviewsResponse>(`/api/moderation/reviews?page=${current}`, { allowForbidden: true });
  // Reported reviews come first, on the first page only.
  const reported = current === 1
    ? await managementFetch<ReportedReviewsResponse>("/api/moderation/reviews/reported", { allowForbidden: true })
    : null;
  const reportedItems = reported?.ok ? reported.value.items : [];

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

      {reported && !reported.ok ? <div className="form-error" role="alert">تعذّر تحميل البلاغات. حاول مرة أخرى بعد قليل.</div> : null}
      {reportedItems.length > 0 ? (
        <section aria-labelledby="reported-reviews">
          <h2 id="reported-reviews">تقييمات مبلّغ عنها ({reported?.ok && reported.value.hasMore ? `${reportedItems.length}+` : reportedItems.length})</h2>
          <p className="notice">الأقدم بلاغاً أولاً. احذف التقييم إن خالف القواعد، أو أبقِه وارفض البلاغات.</p>
          <ul className="my-list" role="list">
            {reportedItems.map((review) => (
              <li key={review.reviewId} className="panel moderation-item">
                <div>
                  <ReviewSummary review={review} />
                  <p className="review-report-count"><strong>{reportCountText(review.reportCount)}</strong></p>
                  <ul className="report-list" role="list">
                    {review.reports.map((report) => (
                      <li key={report.reportId}>
                        <strong>{label(reviewReportReasonLabels, report.reason)}</strong>{" "}
                        <time dateTime={report.createdAt} className="notice">{dateFormat.format(new Date(report.createdAt))}</time>
                        {report.comment ? <p>{report.comment}</p> : null}
                      </li>
                    ))}
                  </ul>
                  {review.reportCount > review.reports.length ? <p className="notice">تظهر أحدث {review.reports.length} بلاغات فقط.</p> : null}
                </div>
                <div className="review-report-actions">
                  <ActionForm action={dismissReviewReports.bind(null, review.reviewId)}>
                    <button className="button secondary" type="submit">إبقاء التقييم ورفض البلاغات</button>
                  </ActionForm>
                  <RemoveForm review={review} />
                </div>
              </li>
            ))}
          </ul>
        </section>
      ) : null}
      {reportedItems.length > 0 ? <h2>كل التقييمات</h2> : null}

      {!reviews.ok ? <div className="form-error" role="alert">تعذّر تحميل التقييمات. حاول مرة أخرى بعد قليل.</div> : null}
      {reviews.ok && reviews.value.items.length === 0 ? <div className="empty">لا توجد تقييمات.</div> : null}

      {reviews.ok && reviews.value.items.length > 0 ? (
        <ul className="my-list" role="list">
          {reviews.value.items.map((review) => (
            <li key={review.reviewId} className="panel moderation-item">
              <ReviewSummary review={review} />
              <RemoveForm review={review} />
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
