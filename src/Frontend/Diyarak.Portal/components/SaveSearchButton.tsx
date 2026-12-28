"use client";

import Link from "next/link";
import { useEffect, startTransition } from "react";
import { saveSearch, setSavedSearchAlerts, type SaveSearchState } from "@/app/my/actions";
import { ActionForm } from "@/components/ActionForm";
import { rememberForSignIn, takeAfterSignIn } from "@/lib/afterSignIn";
import { useFormAction } from "@/lib/formAction";

interface Props {
  query: string;
  name: string;
  signedIn: boolean;
  returnTo: string;
}

/**
 * "Save this search": signed-in users save it in place; others sign in first, and it is saved when they come
 * back (ADR-0251). Whoever saved it can ask for messages at once.
 */
export function SaveSearchButton({ query, name, signedIn, returnTo }: Props) {
  const asked = `search:${query}`;
  const [state, action, pending] = useFormAction<SaveSearchState>(
    async (previous) => {
      // When the session has ended, this leads to the sign-in page and there is no answer: saved after it then.
      rememberForSignIn(asked);
      const answer = (await saveSearch(query, name, previous)) as SaveSearchState | undefined;
      if (answer) takeAfterSignIn(asked);
      return answer ?? previous;
    },
    (message) => ({ status: "error", message }),
  );

  useEffect(() => {
    if (signedIn && takeAfterSignIn(asked)) startTransition(() => action(new FormData()));
  }, [signedIn, query]);

  if (!signedIn)
    return (
      <Link className="button secondary save-search" href={`/login?next=${encodeURIComponent(returnTo)}`} onClick={() => rememberForSignIn(asked)}>
        🔔 احفظ هذا البحث
      </Link>
    );

  if (state.status === "saved")
    return (
      <div className="save-search-form">
        <p className="success" role="status">{state.message} <Link href="/my/searches">عرضها</Link></p>
        {state.alertsFor ? (
          <ActionForm action={setSavedSearchAlerts.bind(null, state.alertsFor, true)}>
            <button className="button secondary" type="submit">نبّهني برسالة SMS عند وجود جديد</button>
          </ActionForm>
        ) : null}
      </div>
    );

  return (
    <form action={action} className="save-search-form">
      <button className="button secondary save-search" type="submit" disabled={pending}>
        {pending ? "جارٍ الحفظ…" : "🔔 احفظ هذا البحث"}
      </button>
      {state.status === "error" ? <p className="form-error" role="alert">{state.message}</p> : null}
    </form>
  );
}
