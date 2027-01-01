"use client";

import type { StopState } from "@/app/alerts/stop/actions";
import { useFormAction } from "@/lib/formAction";

/** Stops messages with the link from one of them. `action` knows the link already. */
export function StopAlertsForm({ action, label, done }: {
  action: (state: StopState, form: FormData) => Promise<StopState>;
  label: string;
  done: string;
}) {
  const [state, stop, pending] = useFormAction<StopState>(action, (error) => ({ error }));

  if (state.stopped) return <p className="success" role="status">{done}</p>;

  return (
    <form className="contact-form" action={stop} onSubmit={(event) => { if (pending) event.preventDefault(); }} aria-busy={pending}>
      {state.error ? <p className="form-error" role="alert">{state.error}</p> : null}
      <button type="submit" className="button">{pending ? "جارٍ الإيقاف…" : label}</button>
    </form>
  );
}
