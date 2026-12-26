import { firstValue, type RawSearchParams } from "./search";

/** How many of the owner's listings one page shows (ADR-0129). */
export const myListingsPageSize = 20;

/** Not a status of its own: published listings to confirm, and paused ones that nobody confirmed (ADR-0163). */
export const awaitingConfirmation = "AwaitingConfirmation";

/** The filters above the list, in the order an owner works through them. */
export const myListingFilters: Record<string, string> = {
  [awaitingConfirmation]: "بانتظار تأكيدك",
  Draft: "مسودات",
  PendingReview: "بانتظار الموافقة",
  Published: "منشورة",
  Paused: "متوقفة",
  Suspended: "موقوفة من الإدارة",
  Closed: "منتهية",
};

export interface MyListingsView {
  status: string;
  text: string;
  page: number;
}

/** What the address asks for; anything unknown is left out. */
export function parseMyListingsView(params: RawSearchParams): MyListingsView {
  const status = firstValue(params.status);
  const page = firstValue(params.page);
  return {
    status: Object.hasOwn(myListingFilters, status) ? status : "",
    text: firstValue(params.q).trim().slice(0, 100),
    page: /^[1-9]\d{0,5}$/.test(page) ? Number(page) : 1,
  };
}

function toQuery({ status, text, page }: MyListingsView): URLSearchParams {
  const query = new URLSearchParams();
  if (status) query.set("status", status);
  if (text) query.set("q", text);
  if (page > 1) query.set("page", String(page));
  return query;
}

/** Leads to the list itself, past the menu and the totals above it. */
export function myListingsHref(view: MyListingsView): string {
  const query = toQuery(view).toString();
  return query ? `/my?${query}#list` : "/my#list";
}

export function myListingsApiPath(view: MyListingsView): string {
  const query = toQuery(view);
  query.set("pageSize", String(myListingsPageSize));
  return `/api/market/listings?${query}`;
}
