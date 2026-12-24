"use client";

import { useFormPost } from "@/lib/formClient";
import { listingFormUrl, publishFailed, type PublishState } from "@/lib/listingFormStates";

export function PublishButton({ listingId, version, photoCount }: { listingId: string; version: number; photoCount: number }) {
  const { state, pending, onSubmit } = useFormPost<PublishState>(listingFormUrl(listingId, "publish"), publishFailed);

  return (
    <form onSubmit={onSubmit} className="publish">
      <input type="hidden" name="version" value={version} />
      {photoCount === 0 ? <p className="notice">ننصح بإضافة صورة واحدة على الأقل قبل النشر.</p> : null}
      <p className="notice">يمكنك تعديل الإعلان وصوره بعد النشر، أو إيقافه مؤقتاً في أي وقت.</p>
      <button className="button" type="submit" disabled={pending}>
        {pending ? "جارٍ النشر…" : "نشر الإعلان"}
      </button>
      {state.error ? <p className="form-error" role="alert">{state.error}</p> : null}
    </form>
  );
}
