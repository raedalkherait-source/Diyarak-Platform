"use client";

import { stopAlerts, type StopState } from "@/app/alerts/stop/actions";
import { useFormAction } from "@/lib/formAction";

export function StopAlertsForm({ token }: { token: string }) {
  const [state, stop, pending] = useFormAction<StopState>(stopAlerts.bind(null, token), (error) => ({ error }));

  if (state.stopped) return <p className="success" role="status">أوقفنا تنبيهات كل عمليات بحثك المحفوظة. العمليات نفسها باقية في حسابك.</p>;

  return (
    <form className="contact-form" action={stop} onSubmit={(event) => { if (pending) event.preventDefault(); }} aria-busy={pending}>
      {state.error ? <p className="form-error" role="alert">{state.error}</p> : null}
      <button type="submit" className="button">{pending ? "جارٍ الإيقاف…" : "أوقف التنبيهات"}</button>
    </form>
  );
}
