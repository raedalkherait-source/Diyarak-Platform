"use client";

import { closeAgency, type CloseAgencyState } from "@/app/my/actions";
import { useFormAction } from "@/lib/formAction";

const dateFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "medium", timeZone: "Asia/Damascus" });

/** Permanently closes the agency after an explicit confirmation, warning about an active package. */
export function CloseAgencyForm({
  version,
  activePackage,
}: {
  version: number;
  /** "unknown" when the packages could not be loaded. */
  activePackage: { listingQuota: number; expiresAt: string } | null | "unknown";
}) {
  const [state, action, pending] = useFormAction<CloseAgencyState>(
    (previous, form) => closeAgency(version, previous, form),
    (error) => ({ error }),
  );

  return (
    <section className="panel" aria-labelledby="close-agency-title">
      <h2 id="close-agency-title">إغلاق المكتب</h2>
      <p className="notice">
        يحذف هذا صفحة المكتب وتوثيقه وباقاته ومشاريعه على المخطط والتقييمات التي كُتبت عنه، نهائياً.
        تبقى إعلاناتك منشورة باسمك كإعلانات شخصية.
      </p>
      {activePackage === "unknown" ? (
        <p className="form-error" role="note">تعذر التحقق من باقاتك الآن. إن كانت لديك باقة فعّالة فستُلغى عند إغلاق المكتب.</p>
      ) : activePackage ? (
        <p className="form-error" role="note">
          لديك باقة فعّالة ({activePackage.listingQuota} إعلان) تنتهي{" "}
          <time dateTime={activePackage.expiresAt}>{dateFormat.format(new Date(activePackage.expiresAt))}</time>.
          ستُلغى عند إغلاق المكتب، وتعود حصتك إلى الباقة المجانية.
        </p>
      ) : null}
      <form action={action} className="danger-confirm-form">
        <label className="checkbox-field">
          <input type="checkbox" name="confirm" value="yes" required />
          أفهم أن إغلاق المكتب نهائي
        </label>
        {state.error ? <p className="form-error" role="alert">{state.error}</p> : null}
        <button type="submit" className="button secondary danger" disabled={pending}>
          {pending ? "جارٍ الإغلاق…" : "أغلق المكتب نهائياً"}
        </button>
      </form>
    </section>
  );
}
