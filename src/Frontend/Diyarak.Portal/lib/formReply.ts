/**
 * What the owner's form routes on the listing page answer (ADR-0100): the form's state to show, or
 * the page to load next.
 */
export type FormReply<State extends object> = State | PageReply;

export interface PageReply {
  location: string;
  /** The form was saved. Without it the page may be the one to sign in again. */
  saved?: true;
  /** What to send with the next edit of the same property (ADR-0157). */
  version?: number;
}

export function isLocation<State extends object>(reply: FormReply<State>): reply is PageReply {
  return typeof (reply as { location?: unknown }).location === "string";
}
