import Link from "next/link";
import { label } from "@/lib/labels";
import { reviewSubjectHref, reviewSubjectLabels } from "@/lib/moderation";
import type { ModerationReview } from "@/lib/reviewReports";

const dateFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium", timeStyle: "short", timeZone: "Asia/Damascus" });

/** A review as moderators read it. Its author is named only through the page of the account (ADR-0323). */
export function ReviewSummary({ review, withAuthor = false }: { review: ModerationReview; withAuthor?: boolean }) {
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
        {withAuthor ? <> · <Link href={`/admin/publishers/${review.authorUserId}`}>حساب الكاتب</Link></> : null}
      </p>
      {withAuthor && review.authorIsStopped ? <p className="notice"><strong>لا يظهر للزوار: كاتبه موقوف.</strong></p> : null}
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
