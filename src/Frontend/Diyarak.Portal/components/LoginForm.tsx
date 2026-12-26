"use client";

import { requestCode, verifyCode, type LoginState } from "@/app/login/actions";
import { useFormAction } from "@/lib/formAction";

const initial: LoginState = { step: "phone", phone: "" };

export function LoginForm({ next }: { next: string }) {
  const [state, setState] = useFormAction<LoginState>(
    async (previous: LoginState, form: FormData) =>
      form.get("intent") === "verify" ? verifyCode(previous, form) : requestCode(previous, form),
    (error, previous, form) => ({ ...previous, phone: String(form.get("phone") ?? previous.phone), error }),
    initial,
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
        </>
      ) : (
        <>
          <p className="notice">
            أرسلنا رمزاً من 6 أرقام إلى <span dir="ltr" translate="no">{state.phone}</span>. الرمز صالح لمدة 5 دقائق.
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
              pattern="[0-9٠-٩۰-۹]{6}"
              maxLength={6}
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
          <input type="hidden" name="phone" value={state.phone} />
        </>
      )}
      {state.error ? <p id="login-error" className="form-error" role="alert">{state.error}</p> : null}
    </form>
  );
}
