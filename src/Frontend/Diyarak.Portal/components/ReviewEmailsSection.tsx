import { setReviewEmails } from "@/app/my/actions";
import { ActionForm } from "@/components/ActionForm";

/** Whether the owner of an agency or a contractor profile hears of new reviews by email (ADR-0326). */
export function ReviewEmailsSection({ enabled }: { enabled: boolean }) {
  return (
    <section className="panel settings-section" id="review-emails" aria-labelledby="review-emails-title">
      <h2 id="review-emails-title">رسائل التقييمات</h2>
      <p className="notice">
        {enabled
          ? "نرسل إليك بريداً عندما يقيّم أحد الزوار مكتبك أو ملفك كمقاول."
          : "أوقفت هذه الرسائل. تجد التقييمات الجديدة في صفحتك وفي إشعارات الموقع."}
      </p>
      <ActionForm action={setReviewEmails.bind(null, !enabled)}>
        <button className="button secondary" type="submit">{enabled ? "أوقف رسائل التقييمات" : "فعّل رسائل التقييمات"}</button>
      </ActionForm>
    </section>
  );
}
