import "server-only";
import { headers } from "next/headers";
import { cache } from "react";
import { nearestForwardedFor } from "./contact";
import type { PublicAgencyProfile } from "./agency";
import type { PublicListing, PublicListingPage } from "./types";
import { ApiUnavailableError, fetchWithDeadline, timeoutFrom } from "./resilience";

export { ApiUnavailableError, orNull, orUnavailable, unavailable } from "./resilience";

const apiUrl = (process.env.DIYARAK_API_URL ?? "http://localhost:5080").replace(/\/$/, "");

/** Cache tag of every public listing response; invalidated when listings change or a saved search opens. */
export const publicListingsTag = "public-listings";

/** Public pages give up on the API after this long and show a friendly "unavailable" state. */
const timeoutMs = timeoutFrom(process.env.DIYARAK_API_TIMEOUT_MS, 8000);

async function getJson<T>(path: string): Promise<T | null> {
  let response: Response;
  // Forward the visitor address so the API's per-client rate limit does not treat every
  // server-rendered page as coming from the portal itself (requires ReverseProxy:KnownProxies).
  const requestHeaders: Record<string, string> = { Accept: "application/json" };
  const client = nearestForwardedFor((await headers()).get("x-forwarded-for"));
  if (client) requestHeaders["X-Forwarded-For"] = client;

  response = await fetchWithDeadline(
    `${apiUrl}${path}`,
    { headers: requestHeaders, next: { revalidate: 30, tags: [publicListingsTag] } },
    timeoutMs,
  );

  if (response.status === 404 || response.status === 400) return null;
  if (!response.ok) {
    const failure = new ApiUnavailableError(`Diyarak API returned ${response.status} for ${path}`);
    console.error(failure.message);
    throw failure;
  }
  return (await response.json()) as T;
}

export function searchListings(query: URLSearchParams): Promise<PublicListingPage | null> {
  return getJson<PublicListingPage>(`/api/market/public/listings?${query.toString()}`);
}

/**
 * Entity lookups are memoised per request: the segment layout checks existence (so a missing id
 * gets a real 404 before streaming starts) and the page and its metadata reuse the same response.
 */
export const getListing = cache((listingId: string): Promise<PublicListing | null> => {
  if (!/^[0-9a-fA-F-]{36}$/.test(listingId)) return Promise.resolve(null);
  return getJson<PublicListing>(`/api/market/public/listings/${listingId}`);
});

export interface PublicAgencyPage {
  agency: PublicAgencyProfile;
  items: PublicListing[];
  page: number;
  hasMore: boolean;
}

export const getAgency = cache((agencyId: string, page = 1): Promise<PublicAgencyPage | null> => {
  if (!/^[0-9a-fA-F-]{36}$/.test(agencyId)) return Promise.resolve(null);
  return getJson<PublicAgencyPage>(`/api/market/public/agencies/${agencyId}?page=${page}`);
});

export interface PublicOffPlanProject {
  id: string;
  name: string;
  description: string | null;
  governorate: string;
  district: string;
  constructionStatus: string;
  totalUnits: number;
  minPriceUsd: number | null;
  maxPriceUsd: number | null;
  expectedCompletion: string | null;
  agency: { id: string; name: string; isVerified: boolean };
}

export interface PublicOffPlanProjectsPage {
  items: PublicOffPlanProject[];
  hasMore: boolean;
}

export function listOffPlanProjects(page = 1, governorate?: string): Promise<PublicOffPlanProjectsPage | null> {
  const params = new URLSearchParams({ page: String(page) });
  if (governorate) params.set("governorate", governorate);
  return getJson<PublicOffPlanProjectsPage>(`/api/market/public/offplan?${params.toString()}`);
}

export const getOffPlanProject = cache((projectId: string): Promise<PublicOffPlanProject | null> => {
  if (!/^[0-9a-fA-F-]{36}$/.test(projectId)) return Promise.resolve(null);
  return getJson<PublicOffPlanProject>(`/api/market/public/offplan/${projectId}`);
});

export interface PriceReportEntry {
  area: string;
  transactionIntent: string;
  propertyCategory: string;
  listingCount: number;
  averagePrice: number;
  /** The middle price: half the listings ask less and half more, so one mistyped price barely moves it (ADR-0095). */
  medianPrice: number;
  minPrice: number;
  maxPrice: number;
  currency: string;
  /** Average of price ÷ living area over listings that state one; null under 3 such listings (ADR-0088). */
  averagePricePerSquareMeter: number | null;
  /** Median of price ÷ living area over the same listings; null under 3 of them (ADR-0095). */
  medianPricePerSquareMeter: number | null;
  areaListingCount: number;
}

export interface PriceReportResponse {
  entries: PriceReportEntry[];
}

export interface PublicContractor {
  id: string;
  name: string;
  description: string | null;
  governorate: string;
  district: string | null;
  specialty: string;
  phone: string;
}

export interface PublicContractorsPage {
  items: PublicContractor[];
  hasMore: boolean;
}

export const getContractor = cache((contractorId: string): Promise<PublicContractor | null> => {
  if (!/^[0-9a-fA-F-]{36}$/.test(contractorId)) return Promise.resolve(null);
  return getJson<PublicContractor>(`/api/market/public/contractors/${contractorId}`);
});

export function listContractors(page = 1, governorate?: string, specialty?: string): Promise<PublicContractorsPage | null> {
  const params = new URLSearchParams({ page: String(page) });
  if (governorate) params.set("governorate", governorate);
  if (specialty) params.set("specialty", specialty);
  return getJson<PublicContractorsPage>(`/api/market/public/contractors?${params.toString()}`);
}

export function getPriceReport(governorate?: string): Promise<PriceReportResponse | null> {
  const path = governorate
    ? `/api/market/public/price-reports/${encodeURIComponent(governorate)}`
    : "/api/market/public/price-reports";
  return getJson<PriceReportResponse>(path);
}

export interface PublicReview {
  id: string;
  authorUserId: string;
  rating: number;
  comment: string | null;
  createdAt: string;
}

export interface PublicReviewsPage {
  items: PublicReview[];
  hasMore: boolean;
}

export interface SubjectRating {
  average: number;
  count: number;
}

export function listReviews(subjectId: string, page = 1): Promise<PublicReviewsPage | null> {
  return getJson<PublicReviewsPage>(`/api/market/public/reviews?subjectId=${subjectId}&page=${page}`);
}

export function getSubjectRating(subjectId: string): Promise<SubjectRating | null> {
  return getJson<SubjectRating>(`/api/market/public/reviews/rating?subjectId=${subjectId}`);
}
