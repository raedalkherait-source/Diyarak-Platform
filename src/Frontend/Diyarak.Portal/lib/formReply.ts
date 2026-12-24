/**
 * What the owner's form routes on the listing page answer (ADR-0100): the form's state to show, or
 * the page to load next.
 */
export type FormReply<State extends object> = State | { location: string };

export function isLocation<State extends object>(reply: FormReply<State>): reply is { location: string } {
  return typeof (reply as { location?: unknown }).location === "string";
}
