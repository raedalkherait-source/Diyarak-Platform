"use client";

import { ReportForm } from "@/components/ReportForm";
import { reportReasonLabels } from "@/lib/moderation";

export function ReportListing({ listingId }: { listingId: string }) {
  return <ReportForm url={`/api/report/${listingId}`} reasons={reportReasonLabels} summary="الإبلاغ عن هذا الإعلان" />;
}
