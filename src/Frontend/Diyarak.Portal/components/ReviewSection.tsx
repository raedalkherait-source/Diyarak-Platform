"use client";

import { keepInput } from "@/lib/keepInput";
import Link from "next/link";
import { useState } from "react";
import { deleteReview, deleteReviewReply, replyToReview, submitReview, type ReviewFormState } from "@/app/my/actions";
import { ActionForm } from "@/components/ActionForm";
import { KeepEdits, type EditsHelp } from "@/components/KeepEdits";
import { ReportForm } from "@/components/ReportForm";
import { ScrollToHash } from "@/components/ScrollToHash";
import { SignInLink } from "@/components/SignInLink";
import { reviewReportReasonLabels } from "@/lib/moderation";
import { useFormAction } from "@/lib/formAction";
import { readFields } from "@/lib/unsavedEdits";
import { useChoice, type ChoiceField } from "@/lib/useChoice";
import type { PublicReview, PublicReviewsPage } from "@/lib/api";
import type { OwnReview } from "@/lib/ownReview";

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
function StarChoice({ value, initial, field }: { value: number; initial: number; field: ChoiceField }) {
  return (
    <span className="star-rating" role="radiogroup" aria-label="تقييمك">
      {[1, 2, 3, 4, 5].map((star) => (
        <label key={star} className={`star interactive ${star <= value ? "filled" : ""}`}>
          <input
            type="radio"
            name="rating"
            value={star}
            className="sr-only"
            defaultChecked={star === initial}
            {...field}
            aria-label={["نجمة واحدة", "نجمتان", "3 نجوم", "4 نجوم", "5 نجوم"][star - 1]}
          />
          <span aria-hidden="true">{star <= value ? "★" : "☆"}</span>
        </label>
      ))}
    </span>
  );
}

interface ReviewSectionProps {
  subjectId: string;
  subjectType: "Contractor" | "Agency";
  /** Null when they could not be read. */
  reviews: PublicReviewsPage | null;
  /** The page of the reviews that is shown, and where the others are. */
  page: number;
  path: string;
  average: number;
  count: number;
  own: OwnReview;
}

interface ReviewFormProps extends Pick<ReviewSectionProps, "subjectId" | "subjectType"> {
  onSent: () => void;
}

function ReviewForm({ account, ...props }: ReviewFormProps & { account: string }) {
  return (
    <KeepEdits listingId={`${account}.${props.subjectId}`} form="review" saved={{ rating: "", comment: "" }} read={readFields}>
      {({ values, onSaved }) => <ReviewFields {...props} values={values} onSaved={onSaved} />}
    </KeepEdits>
  );
}

function ReviewFields({ subjectId, subjectType, onSent, values, onSaved }: ReviewFormProps & Pick<EditsHelp, "values" | "onSaved">) {
  const [state, action, pending] = useFormAction<ReviewFormState>(async (previous, form) => {
    const next = await submitReview(previous, form);
    if (next?.success) {
      onSaved();
      onSent();
    }
    return next;
  }, (formError) => ({ formError }));
  const initial = Number(values.rating) || 0;
  const { chosen, field } = useChoice(String(initial));
  const rating = Number(chosen);

  if (state.success) return null;
  return (
    <form action={action} onSubmit={keepInput(action)} className="review-form">
      <input type="hidden" name="subjectId" value={subjectId} />
      <input type="hidden" name="subjectType" value={subjectType} />
      <div className="review-field">
        <span className="review-label">تقييمك:</span>
        <StarChoice value={rating} initial={initial} field={field} />
      </div>
      <div className="review-field">
        <label htmlFor="review-comment">تعليق (اختياري):</label>
        <textarea id="review-comment" name="comment" maxLength={1000} rows={3} defaultValue={String(values.comment ?? "")} />
      </div>
      {state.formError && <p className="form-error" role="alert">{state.formError}</p>}
      <button type="submit" className="button" disabled={pending || rating === 0}>
        {pending ? "جارٍ الإرسال..." : "أرسل التقييم"}
      </button>
    </form>
  );
}

function OwnerReply({ review, account, onDone }: { review: PublicReview; account: string; onDone: (message: string) => void }) {
  const field = `reply-${review.id}`;
  return (
    // A new answer closes it again.
    <details className="review-reply-form" key={review.reply?.createdAt ?? ""}>
      <summary>{review.reply ? "عدّل ردك" : "ردّ على هذا التقييم"}</summary>
      <KeepEdits listingId={`${account}.${review.id}`} form="reply" saved={{ reply: review.reply?.text ?? "" }} read={readFields}>
        {({ values, onSaved }) => (
          <ActionForm className="review-form" action={async (form) => {
            const answer = await replyToReview(review.id, form);
            if (answer && !answer.error) {
              onSaved();
              onDone("نُشر ردك.");
            }
            return answer;
          }}>
            <div className="review-field">
              <label htmlFor={field}>ردك (يراه كل الزوار):</label>
              <textarea id={field} name="reply" required maxLength={1000} rows={3} defaultValue={String(values.reply)} />
            </div>
            <button type="submit" className="button">انشر الرد</button>
          </ActionForm>
        )}
      </KeepEdits>
      {review.reply ? (
        <ActionForm action={async () => {
          const answer = await deleteReviewReply(review.id);
          if (answer && !answer.error) onDone("حُذف ردك.");
          return answer;
        }}>
          <button type="submit" className="button secondary danger">احذف الرد</button>
        </ActionForm>
      ) : null}
    </details>
  );
}

function ReviewText({ review, subjectType }: { review: PublicReview; subjectType: ReviewSectionProps["subjectType"] }) {
  return (
    <>
      <StarRating value={review.rating} />
      {review.comment && <p className="review-comment">{review.comment}</p>}
      <time className="review-time" dateTime={review.createdAt}>
        {new Date(review.createdAt).toLocaleDateString("ar-SY-u-nu-latn")}
      </time>
      {review.reply ? (
        <div className="review-reply">
          <strong>{subjectType === "Agency" ? "رد المكتب" : "رد المقاول"}</strong>
          <p className="review-comment">{review.reply.text}</p>
          <time className="review-time" dateTime={review.reply.createdAt}>
            {new Date(review.reply.createdAt).toLocaleDateString("ar-SY-u-nu-latn")}
          </time>
        </div>
      ) : null}
    </>
  );
}

export function ReviewSection({ subjectId, subjectType, reviews, page, path, average, count, own }: ReviewSectionProps) {
  const [message, setMessage] = useState<string | null>(null);
  const pageHref = (to: number) => `${path}${to > 1 ? `${path.includes("?") ? "&" : "?"}reviews=${to}` : ""}#reviews`;
  const others = reviews?.items.filter((review) => review.id !== own.review?.id) ?? [];

  return (
    <section className="reviews-section" id="reviews" tabIndex={-1}>
      <ScrollToHash id="reviews" />
      <h2>التقييمات ({count})</h2>
      {count > 0 && (
        <p className="reviews-average">
          <StarRating value={Math.round(average)} /> {average.toFixed(1)} من 5
        </p>
      )}

      {message && <p className="form-success review-success" role="status">{message}</p>}
      {!own.signedIn ? (
        <p>
          <SignInLink className="button secondary" section="reviews">
            {subjectType === "Agency" ? "سجّل الدخول لتقييم هذا المكتب" : "سجّل الدخول لتقييم هذا المقاول"}
          </SignInLink>
        </p>
      ) : own.review ? (
        <div className="review-card own-review">
          <h3>تقييمك</h3>
          <ReviewText review={own.review} subjectType={subjectType} />
          <details className="close-listing">
            <summary>احذف تقييمك</summary>
            <ActionForm action={async () => {
              const answer = await deleteReview(own.review!.id);
              if (answer && !answer.error) setMessage("حُذف تقييمك.");
              return answer;
            }}>
              <p className="notice">يُحذف نهائياً، ويمكنك بعدها كتابة تقييم جديد.</p>
              <button type="submit" className="button secondary danger">نعم، احذفه</button>
            </ActionForm>
          </details>
        </div>
      ) : own.isOwner ? null : (
        <ReviewForm account={own.account} subjectId={subjectId} subjectType={subjectType} onSent={() => setMessage("تم إرسال تقييمك بنجاح!")} />
      )}

      {others.length > 0 ? (
        <ul className="reviews-list" role="list">
          {others.map((review) => (
            <li key={review.id} className="review-card">
              <ReviewText review={review} subjectType={subjectType} />
              {own.isOwner ? <OwnerReply review={review} account={own.account} onDone={setMessage} /> : null}
              <ReportForm
                url={`/api/review-report/${review.id}`}
                reasons={reviewReportReasonLabels}
                summary={review.reply ? "الإبلاغ عن التقييم أو الرد" : "الإبلاغ عن هذا التقييم"}
                className="report review-report"
              />
            </li>
          ))}
        </ul>
      ) : !reviews ? (
        <p className="notice" role="status">تعذّر تحميل التقييمات الآن. حدّث الصفحة بعد قليل.</p>
      ) : page > 1 || own.review ? (
        <p className="notice">لا توجد تقييمات أخرى{page > 1 ? " هنا" : " بعد"}.</p>
      ) : (
        <p className="notice">لا توجد تقييمات بعد.</p>
      )}
      {page > 1 || reviews?.hasMore ? (
        <nav className="pagination" aria-label="صفحات التقييمات">
          {page > 1 ? <Link className="button secondary" href={pageHref(page - 1)} prefetch={false}>→ تقييمات أحدث</Link> : null}
          {reviews?.hasMore ? <Link className="button secondary" href={pageHref(page + 1)} prefetch={false}>تقييمات أقدم ←</Link> : null}
        </nav>
      ) : null}
    </section>
  );
}
