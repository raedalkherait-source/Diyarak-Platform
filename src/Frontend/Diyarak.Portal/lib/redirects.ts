/** Accepts only same-site relative paths to prevent open redirects after sign-in. */
export function safeNextPath(value: string | null | undefined, fallback = "/my"): string {
  if (!value || !value.startsWith("/") || value.startsWith("//") || value.includes("\\")) return fallback;
  return value;
}

/** Tells the server's code which page the visitor is on; proxy.ts sets it for every request (ADR-0252). */
export const pageHeader = "x-diyarak-page";

/** The page to come back to after signing in: a request of it, or of one of its actions; null for the site's own calls. */
export function pageOf(request: { method: string; headers: Headers; nextUrl: URL }): string | null {
  const { pathname, search } = request.nextUrl;
  if (pathname.startsWith("/api/") || pathname === "/login") return null;
  // An action is sent to the address of its page. The address of another form belongs to the form alone.
  return request.method === "GET" || request.headers.has("next-action") ? pathname + search : pathname;
}

/** Where a link to the sign-in page leads from a page. The start page has nothing to come back to. */
export function signInHref(pathname: string, search: string, section = ""): string {
  const page = `${pathname}${search && `?${search}`}${section && `#${section}`}`;
  return pathname === "/" || pathname === "/login" ? "/login" : `/login?next=${encodeURIComponent(page)}`;
}
