"use client";

import { requestCode, verifyCode, type LoginState } from "@/app/login/actions";
import Link from "next/link";
import { useFormAction } from "@/lib/formAction";

export function LoginForm({ next, codeSentTo }: { next: string; codeSentTo: string | null }) {
  const [state, setState] = useFormAction<LoginState>(
    async (previous: LoginState, form: FormData) =>
      form.get("intent") === "verify" ? verifyCode(previous, form) : requestCode(previous, form),
    (error, previous, form) => ({ ...previous, phone: String(form.get("phone") ?? previous.phone), error }),
    codeSentTo ? { step: "code", phone: codeSentTo } : { step: "phone", phone: "" },
  );

  return (
    <form action={setState} className="panel auth-card">
      <h1>تسجيل الدخول</h1>
      <input type="hidden" name="next" value={next} />
      {state.step === "phone" ? (
        <>
          <p className="notice">أدخل رقم جوالك وسنرسل لك رمز تحقق. لا حاجة لكلمة مرور.</p>
          <label className="field">
            رقم الجوال
            <input
              name="phone"
              type="tel"
              inputMode="tel"
              autoComplete="tel"
              enterKeyHint="send"
              spellCheck={false}
              dir="ltr"
              placeholder="09xx xxx xxx"
              defaultValue={state.phone}
              required
              aria-invalid={state.step === "phone" && !!state.error}
              aria-describedby={state.step === "phone" && state.error ? "login-error" : undefined}
            />
          </label>
          <button className="button" type="submit" name="intent" value="request">إرسال الرمز</button>
          <p className="notice">
            بتسجيل الدخول توافق على <Link className="text-link" href="/terms">شروط الاستخدام</Link>. اقرأ أيضاً <Link className="text-link" href="/privacy">سياسة الخصوصية</Link>.
          </p>
        </>
      ) : (
        <>
          <p className="notice">
            أرسلنا رمزاً من 6 أرقام إلى <span dir="ltr" translate="no">{state.phone}</span>. الرمز صالح لمدة 5 دقائق من إرساله.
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
            تغيير الرقم
          </button>
          <input type="hidden" name="phone" value={state.phone} />
        </>
      )}
      {state.error ? <p id="login-error" className="form-error" role="alert">{state.error}</p> : null}
    </form>
  );
}
