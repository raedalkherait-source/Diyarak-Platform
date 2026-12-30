"use client";

import { saveContactPhone, type ContactPhoneState } from "@/app/my/actions";
import { useFormAction } from "@/lib/formAction";

/** The number that visitors call. It is typed, not confirmed, and it does not open the account (ADR-0290). */
export function ContactPhoneForm({ phone }: { phone: string | null }) {
  const [state, action, pending] = useFormAction<ContactPhoneState>(
    saveContactPhone,
    (error, _previous, form) => ({ phone: String(form.get("contactPhone") ?? ""), error }),
    { phone: phone ?? "" },
  );

  return (
    <section className="panel settings-section" id="contact-phone" aria-labelledby="contact-phone-title">
      <h2 id="contact-phone-title">رقم التواصل</h2>
      <p className="notice">
        يظهر هذا الرقم لمن يطلبه من الزوار في إعلاناتك ومشاريعك التي سمحت فيها بالاتصال أو بواتساب. تغييره هنا يغيّره فيها كلها.
        اكتب رقماً لك وراجعه جيداً، فنحن لا نتحقق منه.
      </p>
      <form action={action} className="danger-confirm-form" aria-busy={pending}>
        <label className="field">
          رقم الجوال
          <input
            name="contactPhone"
            type="tel"
            inputMode="tel"
            autoComplete="tel"
            enterKeyHint="done"
            spellCheck={false}
            dir="ltr"
            placeholder="09xx xxx xxx"
            defaultValue={state.phone}
            required
            maxLength={30}
            aria-invalid={!!state.error}
            aria-describedby={state.error ? "contact-phone-error" : undefined}
          />
        </label>
        <button className="button secondary" type="submit" disabled={pending}>احفظ رقم التواصل</button>
        {state.error ? <p id="contact-phone-error" className="form-error" role="alert">{state.error}</p> : null}
        {state.saved ? <p className="success" role="status">حفظنا رقم التواصل.</p> : null}
      </form>
    </section>
  );
}
