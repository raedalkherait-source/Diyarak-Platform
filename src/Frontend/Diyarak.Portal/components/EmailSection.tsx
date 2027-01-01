"use client";

import { changeEmail, type ChangeEmailState } from "@/app/my/actions";
import { EmailSuggestion } from "@/components/EmailSuggestion";
import { useFormAction } from "@/lib/formAction";

/** The address that opens the account, and moving the account to another one (ADR-0269). */
export function EmailSection({ email, codeSentTo }: { email: string; codeSentTo: string | null }) {
  const [state, action, pending] = useFormAction<ChangeEmailState>(
    changeEmail,
    (error, previous, form) => ({ ...previous, email: String(form.get("email") ?? previous.email), error }),
    codeSentTo ? { step: "code", email: codeSentTo } : { step: "email", email: "" },
  );
  const invalid = { "aria-invalid": !!state.error, "aria-describedby": state.error ? "change-email-error" : undefined };

  return (
    <section className="panel settings-section" aria-labelledby="change-email-title">
      <h2 id="change-email-title">بريد حسابك</h2>
      <p>تدخل إلى حسابك بالبريد <strong className="address" dir="ltr" translate="no">{email}</strong>.</p>
      {state.step === "done" ? (
        <p className="success" role="status">تغيّر بريد حسابك. من الآن تدخل بالبريد الجديد وحده، وسجّلنا خروجك من أجهزتك الأخرى.</p>
      ) : null}
      <form action={action} className="danger-confirm-form" aria-busy={pending}>
        {state.step === "code" ? (
          <>
            <p className="notice">
              أرسلنا رمزاً من 6 أرقام إلى <bdi className="address" dir="ltr" translate="no">{state.email}</bdi>. الرمز صالح لمدة 15 دقيقة من إرساله، وقد يتأخر وصوله بضع دقائق. إن لم تجده فابحث في مجلد الرسائل غير المرغوب فيها (Spam).
            </p>
            <label className="field">
              رمز التحقق
              <input name="code" inputMode="numeric" autoComplete="one-time-code" enterKeyHint="done" spellCheck={false} autoCapitalize="off" maxLength={300} dir="ltr" required {...invalid} />
            </label>
            <button className="button" type="submit" name="intent" value="confirm" disabled={pending}>غيّر بريد حسابي</button>
            <button className="button secondary" type="submit" name="intent" value="send" formNoValidate disabled={pending}>إعادة إرسال الرمز</button>
            <button className="button secondary" type="submit" name="intent" value="cancel" formNoValidate disabled={pending}>إلغاء</button>
            <input type="hidden" name="email" value={state.email} />
          </>
        ) : (
          <>
            <p className="notice">
              لديك بريد آخر؟ انقل حسابك إليه قبل أن تخرج من هذا الجهاز. تبقى إعلاناتك ومكتبك وكل ما في حسابك.
              نخرجك من أجهزتك الأخرى، ونرسل تنبيهاً إلى البريد القديم. لا يرى الزوار بريدك.
            </p>
            <label className="field">
              البريد الجديد
              <input name="email" type="email" inputMode="email" autoComplete="off" autoCapitalize="off" maxLength={254} enterKeyHint="send" spellCheck={false} dir="ltr" placeholder="name@example.com" defaultValue={state.email} required {...invalid} />
            </label>
            {state.suggestion ? <EmailSuggestion email={state.suggestion} disabled={pending} /> : <button className="button secondary" type="submit" name="intent" value="send" disabled={pending}>أرسل رمزاً إلى البريد الجديد</button>}
          </>
        )}
        {state.error ? <p id="change-email-error" className="form-error" role="alert">{state.error}</p> : null}
      </form>
    </section>
  );
}
