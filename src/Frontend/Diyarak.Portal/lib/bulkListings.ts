import { isListingId } from "./contact";
import { errorMessage } from "./errors";
import { managementFetch } from "./managementApi";
import { myListingsHref, myListingsPageSize, type MyListingsView } from "./myListings";
import { firstValue, type RawSearchParams } from "./search";

/** Publishing or deleting several drafts from the owner's list (ADR-0130). */
export interface BulkResult {
  action: "publish" | "delete";
  done: number;
  /** Drafts that wait for a moderator instead of being published (ADR-0108). */
  submitted: number;
  /** Chosen drafts that stay as they were. */
  left: number;
  /** Why the first of those stayed: a problem code, or an HTTP status without one. */
  reason: string;
}

/** Failures that every following draft would meet too. */
const stopsAll = (code: string | null, status: number) => code === "market.listing.quota_exceeded" || status === 429 || status >= 500;

/** Runs the existing single calls one after another, so that each keeps its own rules and quota check. */
export async function runBulk(action: BulkResult["action"], chosen: string[]): Promise<BulkResult> {
  const drafts = [...new Set(chosen)]
    .map((value) => /^([^:]+):([1-9]\d{0,9})$/.exec(value))
    .flatMap((match) => (match && isListingId(match[1]!) ? [{ id: match[1]!, version: match[2]! }] : []))
    .slice(0, myListingsPageSize);
  const result: BulkResult = { action, done: 0, submitted: 0, left: 0, reason: "" };

  for (const [index, { id, version }] of drafts.entries()) {
    const reply =
      action === "publish"
        ? await managementFetch(`/api/market/listings/${id}/publish`, { method: "POST", json: { version: Number(version) } })
        : await managementFetch(`/api/market/listings/${id}?version=${version}`, { method: "DELETE" });
    if (reply.ok) {
      if (reply.status === 202) result.submitted++;
      else result.done++;
      continue;
    }

    result.left++;
    result.reason ||= reply.code ?? String(reply.status);
    if (stopsAll(reply.code, reply.status)) {
      result.left += drafts.length - index - 1;
      result.reason = reply.code ?? String(reply.status);
      break;
    }
  }

  return result;
}

/** The list the owner was on, with what happened. */
export function bulkResultHref(view: MyListingsView, result: BulkResult): string {
  const [path, hash] = myListingsHref(view).split("#");
  const query = new URLSearchParams(path!.split("?")[1]);
  query.set("bulk", result.action);
  for (const key of ["done", "submitted", "left"] as const) if (result[key] > 0) query.set(key, String(result[key]));
  if (result.reason) query.set("reason", result.reason);
  return `/my?${query}#${hash}`;
}

/** What happened, as lines to show above the list; null when nothing was asked. */
export function bulkResultText(params: RawSearchParams): { lines: string[]; failed: boolean } | null {
  const action = firstValue(params.bulk);
  if (action !== "publish" && action !== "delete") return null;

  const count = (key: string) => (/^\d{1,2}$/.test(firstValue(params[key])) ? Number(firstValue(params[key])) : 0);
  const done = count("done");
  const submitted = count("submitted");
  const left = count("left");
  const reason = firstValue(params.reason);
  const lines: string[] = [];
  if (done > 0) lines.push(action === "publish" ? `إعلانات نُشرت: ${done}.` : `مسودات حُذفت: ${done}.`);
  if (submitted > 0) lines.push(`إعلانات أُرسلت إلى فريق ديارك ليراجعها قبل نشرها: ${submitted}.`);
  if (left > 0) {
    lines.push(`مسودات بقيت كما هي: ${left}. ${errorMessage(reason, Number(reason) || undefined)}`);
  }
  if (lines.length === 0) lines.push("لم تختر أي مسودة.");
  return { lines, failed: left > 0 || done + submitted === 0 };
}
