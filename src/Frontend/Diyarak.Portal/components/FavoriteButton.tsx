"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { rememberForSignIn, takeAfterSignIn } from "@/lib/afterSignIn";

type State = { status: "loading" } | { status: "signedOut" } | { status: "ready"; isFavorite: boolean; busy: boolean; error?: string };

const messages: Record<string, string> = {
  "market.favorite.limit_reached": "وصلت إلى الحد الأقصى للمحفوظات (200). احذف بعضها أولاً.",
  "market.favorite.listing_not_found": "هذا الإعلان لم يعد متاحاً.",
};

/**
 * Save / unsave a listing. Visitors who are not signed in get a sign-in link that returns here, and then the
 * listing is saved without a second press (ADR-0251).
 */
export function FavoriteButton({ listingId }: { listingId: string }) {
  const [state, setState] = useState<State>({ status: "loading" });

  async function change(next: boolean) {
    // Not shown as saved before the server says so: whoever leaves now may lose it (ADR-0232).
    setState({ status: "ready", isFavorite: !next, busy: true });
    try {
      // Most browsers finish it when the page is left, Safari not always.
      const response = await fetch(`/api/favorites/${listingId}`, { method: next ? "PUT" : "DELETE", keepalive: true });
      const body = (await response.json()) as { signedIn?: boolean; error?: string };
      if (body.signedIn === false) return setState({ status: "signedOut" });
      if (!response.ok) {
        return setState({ status: "ready", isFavorite: !next, busy: false, error: messages[body.error ?? ""] ?? "تعذر الحفظ. حاول مجدداً." });
      }
      setState({ status: "ready", isFavorite: next, busy: false });
    } catch {
      setState({ status: "ready", isFavorite: !next, busy: false, error: "تعذر الاتصال. حاول مجدداً." });
    }
  }

  useEffect(() => {
    let cancelled = false;
    fetch(`/api/favorites/${listingId}`, { cache: "no-store" })
      .then((response) => (response.ok ? response.json() : Promise.reject(new Error(`status ${response.status}`))))
      .then((body: { signedIn: boolean; isFavorite?: boolean }) => {
        if (cancelled) return;
        if (!body.signedIn) return setState({ status: "signedOut" });
        if (takeAfterSignIn(`favorite:${listingId}`) && !body.isFavorite) return void change(true);
        setState({ status: "ready", isFavorite: Boolean(body.isFavorite), busy: false });
      })
      // Nobody knows then who is signed in. The button answers that when it is pressed; saving a listing
      // twice does no harm (ADR-0145).
      .catch(() => !cancelled && setState({ status: "ready", isFavorite: false, busy: false }));
    return () => {
      cancelled = true;
    };
  }, [listingId]);

  if (state.status === "loading") return (
      // As high as the button, or the page moves when it comes (ADR-0238).
      <span className="favorite-button placeholder" aria-hidden="true">
        <span aria-hidden="true">♡</span> احفظ الإعلان
      </span>
    );

  if (state.status === "signedOut")
    return (
      <Link className="favorite-button" href={`/login?next=${encodeURIComponent(`/listings/${listingId}`)}`} onClick={() => rememberForSignIn(`favorite:${listingId}`)}>
        <span aria-hidden="true">♡</span> احفظ الإعلان
      </Link>
    );

  function toggle() {
    if (state.status === "ready" && !state.busy) void change(!state.isFavorite);
  }

  return (
    <span className="favorite-wrap">
      <button
        type="button"
        className={`favorite-button${state.isFavorite ? " active" : ""}`}
        aria-pressed={state.isFavorite}
        onClick={toggle}
        disabled={state.busy}
      >
        <span aria-hidden="true">{state.isFavorite ? "♥" : "♡"}</span> {state.busy ? (state.isFavorite ? "جارٍ الحذف…" : "جارٍ الحفظ…") : state.isFavorite ? "محفوظ في المفضلة" : "احفظ الإعلان"}
      </button>
      {state.error ? <span className="field-error" role="alert">{state.error}</span> : null}
    </span>
  );
}
