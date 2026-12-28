"use client";

import { useEffect, useRef, useState } from "react";
import { createPortal } from "react-dom";
import { EarlyButton } from "@/components/EarlyButton";
import { displayPhone, whatsAppLink } from "@/lib/contact";
import { dockId } from "@/lib/dock";
import type { PublicListingContact } from "@/lib/types";

type State =
  | { kind: "idle" }
  | { kind: "loading" }
  | { kind: "shown"; contact: PublicListingContact }
  | { kind: "error"; message: string };

/**
 * The number of a listing or of a project, on request. With a price it also stays at the lower edge of a phone while
 * its own place is out of view (ADR-0177); both show the same, so the number is asked for once.
 */
export function ContactButton({ subject, headline, dockedPrice }: {
  subject: { listing: string } | { project: string };
  headline: string;
  dockedPrice?: string;
}) {
  const address = "listing" in subject ? `/api/contact/${subject.listing}` : `/api/contact/project/${subject.project}`;
  const [state, setState] = useState<State>({ kind: "idle" });
  const placeRef = useRef<HTMLDivElement>(null);
  const [dock, setDock] = useState<HTMLElement | null>(null);

  useEffect(() => {
    if (!dockedPrice || !placeRef.current || typeof IntersectionObserver === "undefined") return;
    let away = false;
    let pressed = false;
    let timer: ReturnType<typeof setTimeout> | undefined;
    const show = () => setDock(away ? document.getElementById(dockId) : null);
    const observer = new IntersectionObserver((entries) => {
      away = !entries[entries.length - 1]!.isIntersecting;
      if (!pressed) show();
    });
    observer.observe(placeRef.current);

    // Never under a finger: what it pressed would not hear of it (ADR-0238).
    const press = () => {
      clearTimeout(timer);
      pressed = true;
    };
    const release = () => {
      clearTimeout(timer);
      // The click comes a moment after.
      timer = setTimeout(() => {
        pressed = false;
        show();
      }, 50);
    };
    addEventListener("pointerdown", press, true);
    addEventListener("pointerup", release, true);
    addEventListener("pointercancel", release, true);
    return () => {
      observer.disconnect();
      clearTimeout(timer);
      removeEventListener("pointerdown", press, true);
      removeEventListener("pointerup", release, true);
      removeEventListener("pointercancel", release, true);
    };
  }, [dockedPrice]);

  async function reveal() {
    setState({ kind: "loading" });
    try {
      const response = await fetch(address, { cache: "no-store" });
      if (response.status === 429) {
        setState({ kind: "error", message: "طُلبت أرقام كثيرة من شبكتك. سجّل الدخول لإظهار الرقم، أو حاول بعد ربع ساعة." });
        return;
      }
      if (response.status === 404) {
        setState({ kind: "error", message: "معلومات التواصل غير متاحة حالياً." });
        return;
      }
      if (!response.ok) {
        setState({ kind: "error", message: "تعذر إظهار الرقم الآن. انتظر قليلاً ثم حاول مجدداً." });
        return;
      }
      setState({ kind: "shown", contact: (await response.json()) as PublicListingContact });
    } catch {
      setState({ kind: "error", message: "تعذر الاتصال. تحقق من الإنترنت وحاول مجدداً." });
    }
  }

  const actions = (docked: boolean) => {
    if (state.kind !== "shown") {
      return (
        <EarlyButton className="button" onClick={reveal} disabled={state.kind === "loading"}>
          {state.kind === "loading" ? "جارٍ التحميل…" : "إظهار رقم التواصل"}
        </EarlyButton>
      );
    }
    const { contact } = state;
    return (
      <>
        {contact.callUrl ? (
          <a className="button" href={contact.callUrl} dir="ltr" translate="no">
            📞 {displayPhone(contact.phoneNumber)}
          </a>
        ) : null}
        {contact.whatsAppUrl ? (
          <a
            className="button whatsapp"
            href={whatsAppLink(contact.whatsAppUrl, headline, window.location.href)}
            target="_blank"
            rel="noopener noreferrer nofollow"
            referrerPolicy="no-referrer"
          >
            {docked ? "واتساب" : "مراسلة عبر واتساب"}
          </a>
        ) : null}
      </>
    );
  };
  const failure = state.kind === "error" ? <p className="notice" role="alert">{state.message}</p> : null;

  return (
    <div ref={placeRef} className="contact-actions">
      {actions(false)}
      {dock ? null : failure}
      {dock ? createPortal(
        <div className="contact-bar mobile-only" role="region" aria-label="التواصل مع المعلن">
          <div className="container">
            {failure}
            <div className="contact-bar-row">
              {state.kind === "shown" ? null : <strong className="price">{dockedPrice}</strong>}
              {actions(true)}
            </div>
          </div>
        </div>,
        dock,
      ) : null}
    </div>
  );
}
