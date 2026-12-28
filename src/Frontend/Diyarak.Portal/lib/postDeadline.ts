/**
 * Gives up a post that nobody answers (ADR-0248). A connection can stand still without breaking, and the browser then
 * waits for minutes, or for good. Next.js sends one server action after the other, so a form that only stopped waiting
 * would have its next try stand behind the first: the request itself has to end.
 */

/** Longer than the portal waits for the API, so that the server's own answer comes first where there is one. */
export const postDeadlineMs = 90_000;
/** A photo on a slow line, or a file with 200 listings. */
export const fileDeadlineMs = 10 * 60_000;

function hasFile(body: unknown): boolean {
  let found = false;
  if (body instanceof FormData) body.forEach((value) => { if (typeof value !== "string") found = true; });
  return found;
}

/** The time runs until the answer begins. */
export function withPostDeadline(send: typeof fetch): typeof fetch {
  return async (input, init) => {
    if (init?.method !== "POST" || init.signal) return send(input, init);
    const controller = new AbortController();
    const timer = setTimeout(() => controller.abort(), hasFile(init.body) ? fileDeadlineMs : postDeadlineMs);
    try {
      return await send(input, { ...init, signal: controller.signal });
    } finally {
      clearTimeout(timer);
    }
  };
}
