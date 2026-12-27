import { useState, type FormEvent } from "react";
import { isLocation, type FormReply, type PageReply } from "@/lib/formReply";

/**
 * Client half of the listing page's forms (ADR-0100): they post with fetch to a route handler, show
 * the errors it returns, and on success load the next page as a new page. As server actions, the
 * browser often never applied the refreshed page on published listings: the change was saved, but
 * the button kept saying "saving…".
 */

/** How to load target from here: assigning a URL that differs only in its fragment would just scroll. */
export function nextLoad(here: string, target: string): { reload: boolean; href: string } {
  const current = new URL(here);
  const next = new URL(target, current);
  if (next.origin !== current.origin) return { reload: false, href: new URL("/my", current).href };
  return { reload: next.pathname === current.pathname && next.search === current.search, href: next.href };
}

export function loadPage(target: string): void {
  const { reload, href } = nextLoad(window.location.href, target);
  if (!reload) {
    window.location.assign(href);
    return;
  }
  if (href !== window.location.href) window.history.replaceState(window.history.state, "", href);
  window.location.reload();
}

/** Posts body to url and reads its JSON reply; null when there is none (offline, server error, ...). */
export async function postForm<State extends object>(url: string, body: FormData): Promise<FormReply<State> | null> {
  try {
    const response = await fetch(url, {
      method: "POST",
      body,
      headers: { Accept: "application/json" },
      // A signed-out post is redirected to the login page: open this page again instead, so the
      // login page brings the owner back here.
      redirect: "manual",
      cache: "no-store",
    });
    if (response.type === "opaqueredirect") return { location: window.location.href };
    if (!response.ok) return null;
    return (await response.json()) as FormReply<State>;
  } catch {
    return null;
  }
}

/**
 * Submits a form to one of these routes. While the next page loads the form stays pending, so it
 * cannot be sent twice. Give the form method="post" and the same url as its action: pressed before the page's
 * script has arrived, it is then sent as a plain form (ADR-0157).
 *
 * @param options.before Runs before the form is sent, and may change what is sent. Its answer is shown instead of sending the form;
 * "leaving" when another page is loading already.
 * @param options.onSaved Runs when the form is saved, before the next page loads.
 */
export function useFormPost<State extends object>(
  url: string,
  failed: State,
  options: { before?: (body: FormData) => Promise<State | "leaving" | null>; onSaved?: () => void } = {},
) {
  const [state, setState] = useState<State>({} as State);
  const [pending, setPending] = useState(false);

  async function onSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (pending) return;
    const body = new FormData(event.currentTarget);
    setPending(true);
    const refusal = options.before ? await options.before(body) : null;
    if (refusal === "leaving") return;
    if (refusal) {
      setState(refusal);
      setPending(false);
      return;
    }
    const page = await send(body);
    if (page) loadPage(page.location);
  }

  /** Sends the form and shows what it answers, or returns the page to load. Then it is still pending. */
  async function send(body: FormData): Promise<PageReply | null> {
    setPending(true);
    const reply = await postForm<State>(url, body);
    if (reply && isLocation(reply)) {
      if (reply.saved) options.onSaved?.();
      return reply;
    }
    setState(reply ?? failed);
    setPending(false);
    return null;
  }

  /** For a form that is saved and stays on the page. */
  function finish() {
    setState({} as State);
    setPending(false);
  }

  return { state, pending, onSubmit, send, finish };
}
