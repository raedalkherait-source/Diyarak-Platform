"use client";

import { keepInput } from "@/lib/keepInput";
import { useState } from "react";
import { submitReview, type ReviewFormState } from "@/app/my/actions";
import { ReportForm } from "@/components/ReportForm";
import { ScrollToHash } from "@/components/ScrollToHash";
import { SignInLink } from "@/components/SignInLink";
import { reviewReportReasonLabels } from "@/lib/moderation";
import { useFormAction } from "@/lib/formAction";

function StarRating({ value }: { value: number }) {
  return (
    <span className="star-rating" role="img" aria-label={`${value} من 5 نجوم`}>
      {[1, 2, 3, 4, 5].map((star) => (
        <span key={star} className={`star ${star <= value ? "filled" : ""}`}>{star <= value ? "★" : "☆"}</span>
      ))}
    </span>
  );
}

/** Radio buttons behind the stars, so that the arrow keys work as people expect (ADR-0149). */
function StarChoice({ value, onChange }: { value: number; onChange: (value: number) => void }) {
  return (
    <span className="star-rating" role="radiogroup" aria-label="تقييمك">
      {[1, 2, 3, 4, 5].map((star) => (
        <label key={star} className={`star interactive ${star <= value ? "filled" : ""}`}>
          <input
            type="radio"
            name="rating"
            value={star}
            className="sr-only"
            checked={star === value}
            onChange={() => onChange(star)}
            aria-label={["نجمة واحدة", "نجمتان", "3 نجوم", "4 نجوم", "5 نجوم"][star - 1]}
          />
          <span aria-hidden="true">{star <= value ? "★" : "☆"}</span>
        </label>
      ))}
    </span>
  );
}

interface ReviewItem {
  id: string;
  authorUserId: string;
  rating: number;
  comment: string | null;
  createdAt: string;
}

interface ReviewSectionProps {
  subjectId: string;
  subjectType: "Contractor" | "Agency";
  reviews: ReviewItem[];
  average: number;
  count: number;
  hasMore: boolean;
  signedIn: boolean;
}

export function ReviewSection({ subjectId, subjectType, reviews, average, count, hasMore, signedIn }: ReviewSectionProps) {
  const [state, action, pending] = useFormAction<ReviewFormState>(submitReview, (formError) => ({ formError }));
  const [rating, setRating] = useState(0);

  return (
    <section className="reviews-section" id="reviews" tabIndex={-1}>
      <ScrollToHash id="reviews" />
      <h2>التقييمات ({count})</h2>
      {count > 0 && (
        <p className="reviews-average">
          <StarRating value={Math.round(average)} /> {average.toFixed(1)} من 5
        </p>
      )}

      {!signedIn && (
        <p>
          <SignInLink className="button secondary" section="reviews">
            {subjectType === "Agency" ? "سجّل الدخول لتقييم هذا المكتب" : "سجّل الدخول لتقييم هذا المقاول"}
          </SignInLink>
        </p>
      )}
      {signedIn && !state.success && (
        <form action={action} onSubmit={keepInput(action)} className="review-form">
          <input type="hidden" name="subjectId" value={subjectId} />
          <input type="hidden" name="subjectType" value={subjectType} />
          <div className="review-field">
            <span className="review-label">تقييمك:</span>
            <StarChoice value={rating} onChange={setRating} />
          </div>
          <div className="review-field">
            <label htmlFor="review-comment">تعليق (اختياري):</label>
            <textarea id="review-comment" name="comment" maxLength={1000} rows={3} />
          </div>
          {state.formError && <p className="form-error" role="alert">{state.formError}</p>}
          <button type="submit" className="button" disabled={pending || rating === 0}>
            {pending ? "جارٍ الإرسال..." : "أرسل التقييم"}
          </button>
        </form>
      )}
      {state.success && (
        <p className="form-success review-success" role="status">تم إرسال تقييمك بنجاح!</p>
      )}

      {reviews.length > 0 ? (
        <ul className="reviews-list" role="list">
          {reviews.map((review) => (
            <li key={review.id} className="review-card">
              <StarRating value={review.rating} />
              {review.comment && <p className="review-comment">{review.comment}</p>}
              <time className="review-time" dateTime={review.createdAt}>
                {new Date(review.createdAt).toLocaleDateString("ar-SY-u-nu-latn")}
              </time>
              <ReportForm
                url={`/api/review-report/${review.id}`}
                reasons={reviewReportReasonLabels}
                summary="الإبلاغ عن هذا التقييم"
                className="report review-report"
              />
            </li>
          ))}
        </ul>
      ) : (
        <p className="notice">لا توجد تقييمات بعد.</p>
      )}
    </section>
  );
}
