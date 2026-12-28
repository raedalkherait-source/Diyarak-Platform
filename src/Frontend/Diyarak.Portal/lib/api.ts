import "server-only";
import { headers } from "next/headers";
import { cache } from "react";
import { nearestForwardedFor } from "./contact";
import type { PublicAgencyProfile } from "./agency";
import { publicAnswer } from "./publicCache";
import type { PublicListing, PublicListingClosure, PublicListingPage, PublicListingPhoto } from "./types";
import { ApiUnavailableError, fetchTextWithDeadline, timeoutFrom } from "./resilience";

export { ApiUnavailableError, orNull, orUnavailable, unavailable } from "./resilience";

const apiUrl = (process.env.DIYARAK_API_URL ?? "http://localhost:5080").replace(/\/$/, "");

/** Public pages give up on the API after this long and show a friendly "unavailable" state. */
const timeoutMs = timeoutFrom(process.env.DIYARAK_API_TIMEOUT_MS, 8000);

async function getJson<T>(path: string): Promise<T | null> {
  // Forward the visitor address so the API's per-client rate limit does not treat every
  // server-rendered page as coming from the portal itself (requires ReverseProxy:KnownProxies).
  // Reading it also keeps these pages rendered per request, never at build time.
  const requestHeaders: Record<string, string> = { Accept: "application/json" };
  const client = nearestForwardedFor((await headers()).get("x-forwarded-for"));
  if (client) requestHeaders["X-Forwarded-For"] = client;

  const body = await publicAnswer(path, () => readApi(path, requestHeaders));
  // Parsed for each caller, so no page can change what the next one gets.
  return body === null ? null : (JSON.parse(body) as T);
}

/** The body of a 200 answer, or null when the API has no such item. */
async function readApi(path: string, requestHeaders: Record<string, string>): Promise<string | null> {
  const { status, body } = await fetchTextWithDeadline(`${apiUrl}${path}`, { headers: requestHeaders, cache: "no-store" }, timeoutMs);
  if (status === 404 || status === 400) return null;
  if (status !== 200) {
    const failure = new ApiUnavailableError(`Diyarak API returned ${status} for ${path}`);
    console.error(failure.message);
    throw failure;
  }
  return body;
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

/** That a listing which is no longer published was sold or rented in the last 90 days (ADR-0113). */
export const getListingClosure = cache((listingId: string): Promise<PublicListingClosure | null> => {
  if (!/^[0-9a-fA-F-]{36}$/.test(listingId)) return Promise.resolve(null);
  return getJson<PublicListingClosure>(`/api/market/public/listings/${listingId}/closure`);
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

export interface AgencyInDirectory {
  agencyId: string;
  name: string;
  description: string | null;
  governorate: string | null;
  city: string;
  verified: boolean;
  publishedListings: number;
  averageRating: number | null;
  reviewCount: number;
}

export interface AgencyDirectoryPage {
  items: AgencyInDirectory[];
  hasMore: boolean;
}

/** Verified agencies, and others with a published listing (ADR-0200). */
export function listAgencies(page = 1, governorate?: string, search?: string): Promise<AgencyDirectoryPage | null> {
  const params = new URLSearchParams({ page: String(page) });
  if (governorate) params.set("governorate", governorate);
  if (search) params.set("q", search);
  return getJson<AgencyDirectoryPage>(`/api/market/public/agencies?${params.toString()}`);
}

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
  /** In order; the first is the cover (ADR-0209). */
  photos: PublicListingPhoto[];
  agency: { id: string; name: string; isVerified: boolean };
}

export interface PublicOffPlanProjectsPage {
  items: PublicOffPlanProject[];
  hasMore: boolean;
}

export function listOffPlanProjects(page = 1, governorate?: string, agencyId?: string): Promise<PublicOffPlanProjectsPage | null> {
  const params = new URLSearchParams({ page: String(page) });
  if (governorate) params.set("governorate", governorate);
  if (agencyId) params.set("agencyId", agencyId);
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
  /** Photos of the contractor's work, the cover first (ADR-0215). */
  photos: PublicListingPhoto[];
}

export interface ContractorInDirectory extends PublicContractor {
  averageRating: number | null;
  reviewCount: number;
}

export interface PublicContractorsPage {
  items: ContractorInDirectory[];
  hasMore: boolean;
}

export const getContractor = cache((contractorId: string): Promise<PublicContractor | null> => {
  if (!/^[0-9a-fA-F-]{36}$/.test(contractorId)) return Promise.resolve(null);
  return getJson<PublicContractor>(`/api/market/public/contractors/${contractorId}`);
});

/** Published contractors, the best rated first (ADR-0216). */
export function listContractors(page = 1, governorate?: string, specialty?: string, search?: string): Promise<PublicContractorsPage | null> {
  const params = new URLSearchParams({ page: String(page) });
  if (governorate) params.set("governorate", governorate);
  if (specialty) params.set("specialty", specialty);
  if (search) params.set("q", search);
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
  rating: number;
  comment: string | null;
  createdAt: string;
  /** What the owner of the profile answered (ADR-0256). */
  reply: { text: string; createdAt: string } | null;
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
