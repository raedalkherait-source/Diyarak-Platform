import type { NextRequest } from "next/server";
import { projectReportReasonLabels } from "@/lib/moderation";
import { forwardReport } from "@/lib/reportProxy";

/** Same-origin proxy for anonymous reports on off-plan projects (ADR-0191). */
export async function POST(request: NextRequest, context: { params: Promise<{ id: string }> }) {
  const { id } = await context.params;
  return forwardReport(request, id, projectReportReasonLabels, (projectId) => `/api/market/public/offplan/${projectId}/reports`);
}
