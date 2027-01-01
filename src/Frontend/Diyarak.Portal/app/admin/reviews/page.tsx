import { ActionForm } from "@/components/ActionForm";
import type { Metadata } from "next";
import Link from "next/link";
import { dismissReviewReports, removeReview, removeReviewReply } from "../actions";
import { ReviewSummary } from "@/components/ReviewSummary";
import { label } from "@/lib/labels";
import { managementFetch } from "@/lib/managementApi";
import { moderationLogPage, reviewReportReasonLabels } from "@/lib/moderation";
import { firstParams } from "@/lib/pageParams";
import { reportCountText, type ModerationReview, type ReportedReviewsResponse } from "@/lib/reviewReports";

export const metadata: Metadata = { title: "مراجعة التقييمات", robots: { index: false } };

interface ModerationReviewsResponse {
  items: ModerationReview[];
  page: number;
  hasMore: boolean;
}

type Props = { searchParams: Promise<{ page?: string }> };

const dateFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium", timeStyle: "short" });

function RemoveForm({ review: { reviewId, reply } }: { review: ModerationReview }) {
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
        <Link href="/admin/log">سجل المراجعة</Link>. إن تكرر ذلك من كاتب واحد فافتح «حساب الكاتب» وأوقفه.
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
                  <ReviewSummary review={review} withAuthor />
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
              <ReviewSummary review={review} withAuthor />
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
