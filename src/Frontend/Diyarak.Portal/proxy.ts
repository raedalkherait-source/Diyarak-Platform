import { NextResponse, type NextRequest } from "next/server";
import { forwardedFor } from "@/lib/contact";
import { contentSecurityPolicy, createNonce } from "@/lib/contentSecurityPolicy";
import { pageHeader, pageOf, safeNextPath } from "@/lib/redirects";
import { fetchTextWithDeadline, timeoutFrom } from "@/lib/resilience";
import { accessCookie, cookieOptions, needsRenewal, refreshCookie, type SessionTokens } from "@/lib/sessionCookies";
import { waitingPage, waitingPageRetrySeconds } from "@/lib/waitingPage";

const apiUrl = (process.env.DIYARAK_API_URL ?? "http://localhost:5080").replace(/\/$/, "");
/** Every page of a visitor whose access token ran out waits for this call, so it must not hang. */
const timeoutMs = timeoutFrom(process.env.DIYARAK_API_TIMEOUT_MS, 5000);
const protectedPrefixes = ["/my", "/admin"];
const retryCookie = "diyarak_renew_retry";

type Renewal =
  | { kind: "renewed"; tokens: SessionTokens }
  | { kind: "invalid" }
  | { kind: "stale" }
  | { kind: "unavailable" }
  | { kind: "none" };

async function renew(refreshToken: string, request: NextRequest): Promise<Renewal> {
  try {
    const { status, body } = await fetchTextWithDeadline(
      `${apiUrl}/api/auth/session/refresh`,
      {
        method: "POST",
        headers: { "Content-Type": "application/json", Accept: "application/json", ...forwardedFor(request.headers) },
        body: JSON.stringify({ refreshToken }),
        cache: "no-store",
      },
      timeoutMs,
    );
    if (status === 200) return { kind: "renewed", tokens: JSON.parse(body) as SessionTokens };
    if (status === 401) return { kind: "invalid" };
    if (status === 409) return { kind: "stale" };
    return { kind: "unavailable" };
  } catch {
    return { kind: "unavailable" };
  }
}

function isPrefetch(request: NextRequest): boolean {
  return (
    request.headers.get("next-router-prefetch") === "1" ||
    request.headers.get("purpose") === "prefetch" ||
    request.headers.has("x-middleware-prefetch")
  );
}

/** Every page gets its own policy and nonce (ADR-0122). */
export async function proxy(request: NextRequest) {
  const nonce = createNonce();
  const policy = contentSecurityPolicy(nonce);
  // Next.js reads the nonce from the request's policy and puts it on the scripts it writes.
  request.headers.set("Content-Security-Policy", policy);

  const page = pageOf(request);
  if (page) request.headers.set(pageHeader, page);
  else request.headers.delete(pageHeader);

  const response = await continueSession(request, nonce);
  response.headers.set("Content-Security-Policy", policy);
  return response;
}

/**
 * Keeps sessions alive: renews the short-lived access token from the refresh token shortly before
 * it expires, and guards dashboard routes. Renewed cookies are applied to both the response and
 * the current request so server components see the new token immediately. Only a sign-in that has
 * ended leads to the login page, because signing in again takes a code by email (ADR-0114).
 */
async function continueSession(request: NextRequest, nonce: string): Promise<NextResponse> {
  // Background prefetches never rotate tokens: parallel rotations would race the real navigation.
  if (isPrefetch(request)) return NextResponse.next({ request: { headers: request.headers } });

  const path = request.nextUrl.pathname;
  const isProtected = protectedPrefixes.some((prefix) => path === prefix || path.startsWith(`${prefix}/`));
  const access = request.cookies.get(accessCookie)?.value;
  const refresh = request.cookies.get(refreshCookie)?.value;
  const now = Date.now();

  let hasAccess = Boolean(access) && !needsRenewal(access, now - 2 * 60 * 1000);
  let renewal: Renewal = { kind: "none" };

  if (refresh && needsRenewal(access, now)) {
    renewal = await renew(refresh, request);
    if (renewal.kind === "renewed") {
      request.cookies.set(accessCookie, renewal.tokens.accessToken);
      if (renewal.tokens.refreshToken) request.cookies.set(refreshCookie, renewal.tokens.refreshToken);
      hasAccess = true;
    } else if (renewal.kind === "invalid") {
      request.cookies.delete(accessCookie);
      request.cookies.delete(refreshCookie);
      hasAccess = false;
    }
  }

  let response: NextResponse;
  if (isProtected && !hasAccess) {
    if (renewal.kind === "stale" && !request.cookies.has(retryCookie)) {
      // Another request rotated the token a moment ago and is delivering the new cookies.
      // Retry once with whatever the browser holds then, instead of signing the user out.
      response = NextResponse.redirect(request.nextUrl);
      response.cookies.set(retryCookie, "1", { httpOnly: true, sameSite: "lax", path: "/", maxAge: 10 });
      return response;
    }

    if (renewal.kind === "stale" || renewal.kind === "unavailable") {
      // The API cannot answer now, or the answer to an earlier renewal was lost and the API accepts
      // the old token again in a few seconds. The cookies stay as they are.
      const formSent = request.method !== "GET" && request.method !== "HEAD";
      response = new NextResponse(waitingPage(formSent, nonce), {
        status: 503,
        headers: { "Content-Type": "text/html; charset=utf-8", "Cache-Control": "no-store", "Retry-After": String(waitingPageRetrySeconds) },
      });
    } else {
      const login = new URL("/login", request.url);
      // With what the address asks for: a message leads to the listings that wait for the owner (ADR-0163).
      login.searchParams.set("next", pageOf(request) ?? path);
      if (request.headers.has("next-action")) {
        // The form would follow a plain redirect, and take the sign-in page for a lost connection.
        // This is how Next.js itself sends a page to another one (ADR-0142).
        // A browser that is signed in has sent an action without its cookies. When it has them on the way to the
        // sign-in page, the rule below leads back to the form, which keeps what was typed (ADR-0318).
        login.searchParams.set(access || refresh ? "expired" : "missing", "1");
        response = new NextResponse(null, { headers: { "x-action-redirect": `${login.pathname}${login.search};push` } });
      } else {
        response = NextResponse.redirect(login);
      }
    }
  } else if (path === "/login" && hasAccess && request.method === "GET" && !request.nextUrl.searchParams.has("expired")) {
    // Still signed in: a page that could not tell, during a short outage, sent them here.
    response = NextResponse.redirect(new URL(safeNextPath(request.nextUrl.searchParams.get("next")), request.url));
  } else {
    response = NextResponse.next({ request: { headers: request.headers } });
  }

  if (request.cookies.has(retryCookie)) response.cookies.delete(retryCookie);

  if (renewal.kind === "renewed") {
    const { tokens } = renewal;
    response.cookies.set(accessCookie, tokens.accessToken, cookieOptions(new Date(tokens.expiresAt)));
    if (tokens.refreshToken && tokens.refreshTokenExpiresAt)
      response.cookies.set(refreshCookie, tokens.refreshToken, cookieOptions(new Date(tokens.refreshTokenExpiresAt)));
  } else if (renewal.kind === "invalid") {
    response.cookies.delete(accessCookie);
    response.cookies.delete(refreshCookie);
  }

  return response;
}

export const config = {
  // Pages only: skip static assets, optimized images, proxied photos and machine endpoints.
  matcher: ["/((?!_next/|media/|api/health|robots\\.txt|sitemap\\.xml|manifest\\.json|sw\\.js|favicon\\.ico|icon[^/]*).*)"],
};
