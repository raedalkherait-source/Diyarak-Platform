import type { ReactNode } from "react";
import { notFound } from "next/navigation";
import { getListing, orUnavailable } from "@/lib/api";

/**
 * Existence gate for the listing page. It sits above this segment's loading.tsx Suspense boundary, so
 * a missing id calls notFound() before any HTML is streamed and the response is a real 404 (the
 * page itself only runs after the shell is flushed with 200). The lookup is memoised per request,
 * so the page and generateMetadata reuse it; an unavailable API falls through to the page.
 */
export default async function ListingLayout({ children, params }: { children: ReactNode; params: Promise<{ id: string }> }) {
  const { id } = await params;
  if ((await orUnavailable(getListing(id))) === null) notFound();
  return children;
}
