import type { NextRequest } from "next/server";
import { reviewReportReasonLabels } from "@/lib/moderation";
import { forwardReport } from "@/lib/reportProxy";

/** Same-origin proxy for anonymous review reports (ADR-0102). */
export async function POST(request: NextRequest, context: { params: Promise<{ id: string }> }) {
  const { id } = await context.params;
  return forwardReport(request, id, reviewReportReasonLabels, (reviewId) => `/api/market/public/reviews/${reviewId}/reports`);
}
