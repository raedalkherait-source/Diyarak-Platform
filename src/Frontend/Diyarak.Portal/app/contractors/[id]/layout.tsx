import type { ReactNode } from "react";
import { notFound } from "next/navigation";
import { getContractor, orUnavailable } from "@/lib/api";

/**
 * Existence gate for the contractor page. It sits above this segment's loading.tsx Suspense
 * boundary, so a missing or unpublished id calls notFound() before any HTML is streamed and the
 * response is a real 404. The lookup is memoised per request, so the page and generateMetadata
 * reuse it; an unavailable API falls through to the page.
 */
export default async function ContractorLayout({ children, params }: { children: ReactNode; params: Promise<{ id: string }> }) {
  const { id } = await params;
  if ((await orUnavailable(getContractor(id))) === null) notFound();
  return children;
}
