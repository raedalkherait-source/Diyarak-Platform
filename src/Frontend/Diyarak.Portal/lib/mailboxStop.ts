import "server-only";
import { NextResponse, type NextRequest } from "next/server";
import { publicPost } from "@/lib/managementApi";

const noStore = { "Cache-Control": "no-store" };

/** What a message's link for stopping such messages needs (ADR-0291): `endpoint` of the API stops them, `page` asks a person first. */
export function mailboxStop(endpoint: string, page: string) {
  return {
    /** The mailbox's own button for unsubscribing (RFC 8058). It comes from the mail provider, so without an origin or cookies. */
    async POST(request: NextRequest) {
      const result = await publicPost(endpoint, { token: request.nextUrl.searchParams.get("t") ?? "" });
      if (result.ok) return new NextResponse(null, { status: 200, headers: noStore });
      return new NextResponse(null, { status: result.status >= 400 && result.status < 500 ? result.status : 503, headers: noStore });
    },

    /** Some programs open the address instead. Opening it stops nothing. */
    GET(request: NextRequest) {
      const token = encodeURIComponent(request.nextUrl.searchParams.get("t") ?? "");
      return new NextResponse(null, { status: 303, headers: { ...noStore, Location: `${page}?t=${token}` } });
    },
  };
}
