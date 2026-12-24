import type { NextRequest } from "next/server";
import { reportReasonLabels } from "@/lib/moderation";
import { forwardReport } from "@/lib/reportProxy";

/** Same-origin proxy for anonymous listing reports. */
export async function POST(request: NextRequest, context: { params: Promise<{ id: string }> }) {
  const { id } = await context.params;
  return forwardReport(request, id, reportReasonLabels, (listingId) => `/api/market/public/listings/${listingId}/reports`);
}
