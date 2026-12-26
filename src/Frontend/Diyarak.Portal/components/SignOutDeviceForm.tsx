"use client";

import { signOutDevice, type SignOutDeviceState } from "@/app/my/actions";
import { useFormAction } from "@/lib/formAction";

/** Signs one other device out; the list refreshes without it (ADR-0098). */
export function SignOutDeviceForm({ sessionId, label }: { sessionId: string; label: string }) {
  const [state, action, pending] = useFormAction<SignOutDeviceState>(signOutDevice.bind(null, sessionId), (error) => ({ error }));

  return (
    <form action={action} className="device-sign-out">
      <button type="submit" className="button secondary" disabled={pending} aria-label={`تسجيل الخروج من ${label}`}>
        {pending ? "جارٍ تسجيل الخروج…" : "تسجيل الخروج منه"}
      </button>
      {state.error ? <p className="form-error" role="alert">{state.error}</p> : null}
    </form>
  );
}
