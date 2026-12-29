"use client";

import { changePhone, type ChangePhoneState } from "@/app/my/actions";
import { useFormAction } from "@/lib/formAction";

/** The number that opens the account, and moving the account to another one (ADR-0269). */
export function PhoneSection({ phone, codeSentTo }: { phone: string; codeSentTo: string | null }) {
  const [state, action, pending] = useFormAction<ChangePhoneState>(
    changePhone,
    (error, previous, form) => ({ ...previous, phone: String(form.get("phone") ?? previous.phone), error }),
    codeSentTo ? { step: "code", phone: codeSentTo } : { step: "phone", phone: "" },
  );
  const invalid = { "aria-invalid": !!state.error, "aria-describedby": state.error ? "change-phone-error" : undefined };

  return (
    <section className="panel settings-section" aria-labelledby="change-phone-title">
      <h2 id="change-phone-title">رقم حسابك</h2>
      <p>تدخل إلى حسابك بالرقم <strong dir="ltr" translate="no">{phone}</strong>.</p>
      {state.step === "done" ? (
        <p className="success" role="status">تغيّر رقم حسابك. من الآن تدخل بالرقم الجديد وحده، وسجّلنا خروجك من أجهزتك الأخرى.</p>
      ) : null}
      <form action={action} className="danger-confirm-form" aria-busy={pending}>
        {state.step === "code" ? (
          <>
            <p className="notice">
              أرسلنا رمزاً من 6 أرقام إلى <span dir="ltr" translate="no">{state.phone}</span>. الرمز صالح لمدة 5 دقائق من إرساله.
            </p>
            <label className="field">
              رمز التحقق
              <input name="code" inputMode="numeric" autoComplete="one-time-code" enterKeyHint="done" spellCheck={false} autoCapitalize="off" maxLength={300} dir="ltr" required {...invalid} />
            </label>
            <button className="button" type="submit" name="intent" value="confirm" disabled={pending}>غيّر رقم حسابي</button>
            <button className="button secondary" type="submit" name="intent" value="send" formNoValidate disabled={pending}>إعادة إرسال الرمز</button>
            <button className="button secondary" type="submit" name="intent" value="cancel" formNoValidate disabled={pending}>إلغاء</button>
            <input type="hidden" name="phone" value={state.phone} />
          </>
        ) : (
          <>
            <p className="notice">
              غيّرت رقمك أو ستغيّره؟ انقل حسابك إلى الرقم الجديد قبل أن تخرج من هذا الجهاز. تبقى إعلاناتك ومكتبك وكل ما في حسابك،
              ويظهر الرقم الجديد للزوار بدل القديم. نخرجك من أجهزتك الأخرى، ونرسل تنبيهاً إلى الرقم القديم.
            </p>
            <label className="field">
              الرقم الجديد
              <input name="phone" type="tel" inputMode="tel" autoComplete="off" enterKeyHint="send" spellCheck={false} dir="ltr" placeholder="09xx xxx xxx" defaultValue={state.phone} required {...invalid} />
            </label>
            <button className="button secondary" type="submit" name="intent" value="send" disabled={pending}>أرسل رمزاً إلى الرقم الجديد</button>
          </>
        )}
        {state.error ? <p id="change-phone-error" className="form-error" role="alert">{state.error}</p> : null}
      </form>
    </section>
  );
}
