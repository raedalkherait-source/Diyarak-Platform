"use client";

import { useEffect, useRef, useState } from "react";
import { createPortal } from "react-dom";
import { EarlyButton } from "@/components/EarlyButton";
import { SafetyAdvice } from "@/components/SafetyAdvice";
import { SignInLink } from "@/components/SignInLink";
import { rememberForSignIn, takeAfterSignIn } from "@/lib/afterSignIn";
import { contractorTelHref, contractorWhatsAppHref, displayPhone, whatsAppLink } from "@/lib/contact";
import { dockId } from "@/lib/dock";
import type { PublicListingContact } from "@/lib/types";

type Subject = { listing: string } | { project: string } | { contractor: string };

type State =
  | { kind: "idle" }
  | { kind: "loading" }
  | { kind: "shown"; contact: Pick<PublicListingContact, "phoneNumber"> & Partial<PublicListingContact> }
  | { kind: "error"; message: string; signInHelps?: boolean };

/** The links that a number is shown with. The API only tells how a contractor wrote theirs, which can be a landline. */
function linksTo(contact: Extract<State, { kind: "shown" }>["contact"], subject: Subject, headline: string) {
  if ("contractor" in subject) return { call: contractorTelHref(contact.phoneNumber), whatsApp: contractorWhatsAppHref(contact.phoneNumber, headline) };
  return { call: contact.callUrl, whatsApp: contact.whatsAppUrl ? whatsAppLink(contact.whatsAppUrl, headline, window.location.href) : null };
}

/**
 * The number of a listing, a project or a contractor, on request. With a price it also stays at the lower edge of a phone while
 * its own place is out of view (ADR-0177); both show the same, so the number is asked for once.
 */
export function ContactButton({ subject, headline, dockedPrice }: {
  subject: Subject;
  /** The title of the listing or project, or the name of the contractor. */
  headline: string;
  dockedPrice?: string;
}) {
  const [kind, address] = "listing" in subject ? ["listing" as const, `/api/contact/${subject.listing}`]
    : "project" in subject ? ["project" as const, `/api/contact/project/${subject.project}`]
    : ["contractor" as const, `/api/contact/contractor/${subject.contractor}`];
  const advice = <SafetyAdvice about={kind} />;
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

  useEffect(() => {
    // The page has two of these, one for phones and one beside the listing. Only the one that shows asks.
    if (placeRef.current?.offsetParent && takeAfterSignIn(`contact:${address}`)) void reveal();
  }, [address]);

  async function reveal() {
    setState({ kind: "loading" });
    try {
      const response = await fetch(address, { cache: "no-store" });
      if (response.status === 429) {
        const signedIn = ((await response.json().catch(() => null)) as { signedIn?: boolean } | null)?.signedIn === true;
        setState(signedIn
          ? { kind: "error", message: "طلبت أرقاماً كثيرة. حاول بعد ربع ساعة." }
          : { kind: "error", message: "طُلبت أرقام كثيرة من شبكتك. سجّل الدخول لإظهار الرقم، أو حاول بعد ربع ساعة.", signInHelps: true });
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
    const { call, whatsApp } = linksTo(contact, subject, headline);
    return (
      <>
        {call ? (
          <a className="button" href={call} dir="ltr" translate="no">
            📞 {displayPhone(contact.phoneNumber)}
          </a>
        ) : null}
        {whatsApp ? (
          <a
            className="button whatsapp"
            href={whatsApp}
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
  const failure = state.kind === "error" ? (
    <div className="contact-failure">
      <p className="notice" role="alert">{state.message}</p>
      {state.signInHelps ? (
        <SignInLink className="button secondary" onClick={() => rememberForSignIn(`contact:${address}`)}>سجّل الدخول لإظهار الرقم</SignInLink>
      ) : null}
    </div>
  ) : null;

  return (
    <div ref={placeRef} className="contact-actions">
      {actions(false)}
      {dock ? null : failure}
      {advice}
      {dock ? createPortal(
        <div className="contact-bar mobile-only" role="region" aria-label="التواصل مع المعلن">
          <div className="container">
            {failure}
            {/* Above the buttons, which stay where the finger is. */}
            {state.kind === "shown" ? advice : null}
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
