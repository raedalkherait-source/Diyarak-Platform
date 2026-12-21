import type { ReactNode } from "react";
import { notFound } from "next/navigation";
import { getAgency, orUnavailable } from "@/lib/api";

/**
 * Existence gate for the agency page. It sits above this segment's loading.tsx Suspense boundary, so
 * a missing id calls notFound() before any HTML is streamed and the response is a real 404 (the
 * page itself only runs after the shell is flushed with 200). The lookup is memoised per request,
 * so the page and generateMetadata reuse it; an unavailable API falls through to the page.
 */
export default async function AgencyLayout({ children, params }: { children: ReactNode; params: Promise<{ id: string }> }) {
  const { id } = await params;
  if ((await orUnavailable(getAgency(id, 1))) === null) notFound();
  return children;
}
