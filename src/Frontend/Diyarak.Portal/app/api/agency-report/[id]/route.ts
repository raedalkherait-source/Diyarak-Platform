import type { NextRequest } from "next/server";
import { agencyReportReasonLabels } from "@/lib/moderation";
import { forwardReport } from "@/lib/reportProxy";

/** Same-origin proxy for anonymous reports on agencies (ADR-0196). */
export async function POST(request: NextRequest, context: { params: Promise<{ id: string }> }) {
  const { id } = await context.params;
  return forwardReport(request, id, agencyReportReasonLabels, (agencyId) => `/api/market/public/agencies/${agencyId}/reports`);
}
