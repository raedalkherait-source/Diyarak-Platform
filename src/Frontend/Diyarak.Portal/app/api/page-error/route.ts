import { NextResponse, type NextRequest } from "next/server";
import { browserName, pageKind, plainMessage, recordPageError } from "@/lib/pageErrors";
import { isSiteOrigin } from "@/lib/site";
import { isLikelyBot } from "@/lib/statistics";

/** More than the page sends. */
const maximumBytes = 2000;

/** A page of ours failed in somebody's browser (ADR-0168). Always 204: it is sent without waiting for an answer. */
export async function POST(request: NextRequest) {
  const done = new NextResponse(null, { status: 204, headers: { "Cache-Control": "no-store" } });
  const origin = request.headers.get("origin");
  const agent = request.headers.get("user-agent");
  const length = Number(request.headers.get("content-length") ?? NaN);
  if (!origin || !isSiteOrigin(request, origin) || isLikelyBot(agent) || !(length <= maximumBytes)) return done;

  let body: { page?: unknown; message?: unknown } | null;
  try {
    body = JSON.parse(await request.text()) as typeof body;
  } catch {
    return done;
  }

  const page = pageKind(body?.page);
  if (!page) return done;
  const browser = browserName(agent);
  if (recordPageError(page, browser)) console.error(`A page failed in a browser: ${page} in ${browser}: ${plainMessage(body?.message)}`);
  return done;
}
