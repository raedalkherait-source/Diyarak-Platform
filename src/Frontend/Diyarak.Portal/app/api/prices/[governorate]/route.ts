import { getPriceReport, orUnavailable, unavailable } from "@/lib/api";
import { governorateLabels } from "@/lib/labels";

const headers = { "Cache-Control": "no-store", "X-Robots-Tag": "noindex, nofollow" };

/** The prices by district, same-origin, for the estimator when another governorate is chosen there (ADR-0235). */
export async function GET(_request: Request, context: { params: Promise<{ governorate: string }> }): Promise<Response> {
  const { governorate } = await context.params;
  if (!Object.hasOwn(governorateLabels, governorate)) return Response.json({ error: "not_found" }, { status: 404, headers });

  const report = await orUnavailable(getPriceReport(governorate));
  if (report === unavailable) return Response.json({ error: "unavailable" }, { status: 503, headers });
  return Response.json({ entries: report?.entries ?? [] }, { headers });
}
