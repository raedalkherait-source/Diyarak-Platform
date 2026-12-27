import type { NextRequest } from "next/server";
import { contractorReportReasonLabels } from "@/lib/moderation";
import { forwardReport } from "@/lib/reportProxy";

/** Same-origin proxy for anonymous reports on contractors (ADR-0194). */
export async function POST(request: NextRequest, context: { params: Promise<{ id: string }> }) {
  const { id } = await context.params;
  return forwardReport(request, id, contractorReportReasonLabels, (contractorId) => `/api/market/public/contractors/${contractorId}/reports`);
}
