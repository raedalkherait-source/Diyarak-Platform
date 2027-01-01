"use client";

import { requestCode, verifyCode, type LoginState } from "@/app/login/actions";
import { EmailSuggestion } from "@/components/EmailSuggestion";
import Link from "next/link";
import { useFormAction } from "@/lib/formAction";

export function LoginForm({ next, codeSentTo }: { next: string; codeSentTo: string | null }) {
  const [state, setState] = useFormAction<LoginState>(
    async (previous: LoginState, form: FormData) =>
      form.get("intent") === "verify" ? verifyCode(previous, form) : requestCode(previous, form),
    (error, previous, form) => ({ ...previous, email: String(form.get("email") ?? previous.email), error }),
    codeSentTo ? { step: "code", email: codeSentTo } : { step: "email", email: "" },
  );

  return (
    <form action={setState} className="panel auth-card">
      <h1>تسجيل الدخول</h1>
      <input type="hidden" name="next" value={next} />
      {state.step === "email" ? (
        <>
          <p className="notice">أدخل بريدك الإلكتروني وسنرسل إليه رمز تحقق. لا حاجة لكلمة مرور.</p>
          <label className="field">
            البريد الإلكتروني
            <input
              name="email"
              type="email"
              inputMode="email"
              autoComplete="email"
              autoCapitalize="off"
              maxLength={254}
              enterKeyHint="send"
              spellCheck={false}
              dir="ltr"
              placeholder="name@example.com"
              defaultValue={state.email}
              required
              aria-invalid={state.step === "email" && !!state.error}
              aria-describedby={state.step === "email" && state.error ? "login-error" : undefined}
            />
          </label>
          {state.suggestion ? <EmailSuggestion email={state.suggestion} /> : <button className="button" type="submit" name="intent" value="request">إرسال الرمز</button>}
          <p className="notice">
            بتسجيل الدخول توافق على <Link className="text-link" href="/terms">شروط الاستخدام</Link>. اقرأ أيضاً <Link className="text-link" href="/privacy">سياسة الخصوصية</Link>.
          </p>
        </>
      ) : (
        <>
          <p className="notice">
            أرسلنا رمزاً من 6 أرقام إلى <bdi className="address" dir="ltr" translate="no">{state.email}</bdi>. الرمز صالح لمدة 15 دقيقة من إرساله، وقد يتأخر وصوله بضع دقائق. إن لم تجده فابحث في مجلد الرسائل غير المرغوب فيها (Spam).
          </p>
          <label className="field">
            رمز التحقق
            <input
              name="code"
              inputMode="numeric"
              autoComplete="one-time-code"
              enterKeyHint="done"
              spellCheck={false}
              autoCapitalize="off"
              maxLength={300}
              dir="ltr"
              required
              autoFocus
              aria-invalid={state.step === "code" && !!state.error}
              aria-describedby={state.step === "code" && state.error ? "login-error" : undefined}
            />
          </label>
          <button className="button" type="submit" name="intent" value="verify">دخول</button>
          <button className="button secondary" type="submit" name="intent" value="request" formNoValidate>
            إعادة إرسال الرمز
          </button>
          <button className="button secondary" type="submit" name="intent" value="change" formNoValidate>
            تغيير البريد
          </button>
          <input type="hidden" name="email" value={state.email} />
        </>
      )}
      {state.error ? <p id="login-error" className="form-error" role="alert">{state.error}</p> : null}
    </form>
  );
}
