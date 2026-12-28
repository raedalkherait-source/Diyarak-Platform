import { forwardedFor } from "@/lib/contact";
import { apiBaseUrl } from "@/lib/managementApi";
import { fetchWithDeadline, timeoutFrom } from "@/lib/resilience";
import { getSessionToken } from "@/lib/session";

const exportTimeoutMs = timeoutFrom(process.env.DIYARAK_MANAGEMENT_TIMEOUT_MS, 60_000);

/** Relative redirects keep the visitor on the public host, whatever host the portal sees. */
function redirectTo(location: string): Response {
  return new Response(null, { status: 303, headers: { Location: location, "Cache-Control": "no-store" } });
}

/**
 * Downloads the signed-in user's data export (ADR-0082). The API builds the file; this route only
 * adds the session token, so the token never reaches the browser.
 */
export async function GET(request: Request): Promise<Response> {
  const token = await getSessionToken();
  if (!token) return redirectTo("/login?next=/my/settings");

  let response: Response;
  let body: string;
  try {
    response = await fetchWithDeadline(
      `${apiBaseUrl()}/api/account/export`,
      { headers: { Accept: "application/json", Authorization: `Bearer ${token}`, ...forwardedFor(request.headers) }, cache: "no-store" },
      exportTimeoutMs,
    );
    body = await response.text();
  } catch {
    return redirectTo("/my/settings?export=failed");
  }

  if (response.status === 401 || response.status === 403) return redirectTo("/login?expired=1&next=/my/settings");
  if (!response.ok) return redirectTo("/my/settings?export=failed");

  return new Response(body, {
    headers: {
      // Not JSON: WebKit shows that as a page of code instead of downloading it, whatever the next line says (ADR-0261).
      "Content-Type": "application/octet-stream",
      "Content-Disposition": response.headers.get("Content-Disposition") ?? 'attachment; filename="diyarak-data.json"',
      "Cache-Control": "private, no-store",
      "X-Content-Type-Options": "nosniff",
    },
  });
}
