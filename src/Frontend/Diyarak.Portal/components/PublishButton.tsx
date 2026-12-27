"use client";

import { useFormPost } from "@/lib/formClient";
import { saveEdits } from "@/lib/unsavedEdits";
import { listingFormUrl, publishFailed, type PublishState } from "@/lib/listingFormStates";

/**
 * The draft's publish button. When the API says this publisher's drafts wait for a moderator
 * (ADR-0108), it says so before it is pressed (ADR-0109); the 202 reply still leads to the
 * "submitted" notice if the setting changes in between.
 *
 * It first saves what was typed in the property's form below it (ADR-0157).
 */
export function PublishButton({
  listingId,
  version,
  photoCount,
  reviewBeforePublication,
}: {
  listingId: string;
  version: number;
  /** Null when the photos could not be loaded. */
  photoCount: number | null;
  reviewBeforePublication: boolean;
}) {
  const { state, pending, onSubmit } = useFormPost<PublishState>(listingFormUrl(listingId, "publish"), publishFailed, {
    before: async () => {
      const details = await saveEdits(listingId);
      if (details === "leaving") return details;
      return details === "refused" ? { error: "لم يُنشر الإعلان، لأن تفاصيل العقار لم تُحفظ. الخطأ ظاهر في قسم «تفاصيل العقار»." } : null;
    },
  });

  return (
    <form method="post" action={listingFormUrl(listingId, "publish")} onSubmit={onSubmit} className="publish">
      <input type="hidden" name="version" value={version} />
      {photoCount === 0 ? <p className="notice">ننصح بإضافة صورة واحدة على الأقل قبل النشر.</p> : null}
      {reviewBeforePublication ? (
        <p className="notice">
          سيراجع فريق ديارك هذا الإعلان قبل نشره، ويظهر للزوار بعد الموافقة عليه. ستصلك رسالة بالقرار، ويمكنك تعديله
          أثناء المراجعة أو سحبه منها.
        </p>
      ) : null}
      <p className="notice">يمكنك تعديل الإعلان وصوره بعد النشر، أو إيقافه مؤقتاً في أي وقت.</p>
      <button className="button" type="submit" disabled={pending}>
        {reviewBeforePublication ? (pending ? "جارٍ الإرسال…" : "إرسال للمراجعة") : pending ? "جارٍ النشر…" : "نشر الإعلان"}
      </button>
      {state.error ? <p className="form-error" role="alert">{state.error}</p> : null}
    </form>
  );
}
