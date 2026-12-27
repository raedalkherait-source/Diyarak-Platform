import type { AgencyNamesake, OwnerAgency } from "./agency";
import { normalizePhone } from "./phone";

export interface ModerationAgencyPackage {
  packageId: string;
  listingQuota: number;
  expiresAt: string;
  note: string | null;
  createdAt: string;
}

/** An agency as moderators see it: the owner's phone and the package that sets its listing quota. */
export interface ModerationAgency {
  agencyId: string;
  name: string;
  governorate: string | null;
  city: string;
  verificationStatus: OwnerAgency["verificationStatus"];
  registrationNumber: string | null;
  verifiedAt: string | null;
  suspensionReason: string | null;
  /** When it asked for a decision, or null. */
  reviewRequestedAt: string | null;
  ownerPhoneNumber: string | null;
  activePackage: ModerationAgencyPackage | null;
  /** Other agencies with the same name; only when one agency is loaded. */
  namesakes?: AgencyNamesake[] | null;
}

export interface ModerationAgenciesResponse {
  items: ModerationAgency[];
  page: number;
  hasMore: boolean;
}

export interface AgencyPackageDetail extends ModerationAgencyPackage {
  isRevoked: boolean;
  revokedAt: string | null;
}

/** Agencies without an active package may keep this many listings active (AgencyPackage.DefaultFreeQuota). */
export const freeListingQuota = 5;

export const maximumSearchLength = 100;

/**
 * The text sent to the agency search. A phone number in any form moderators type (09..., 00963...,
 * Arabic-Indic digits) becomes E.164 so it matches the owner's account; anything else is a name.
 */
export function agencySearchText(value: string | undefined): string {
  const text = (value ?? "").trim().slice(0, maximumSearchLength);
  if (!text) return "";
  return normalizePhone(text) ?? text;
}

export type PackageState = "active" | "expired" | "revoked";

export function packageState(item: Pick<AgencyPackageDetail, "isRevoked" | "expiresAt">, now: Date): PackageState {
  if (item.isRevoked) return "revoked";
  return new Date(item.expiresAt).getTime() > now.getTime() ? "active" : "expired";
}

export const packageStateLabels: Record<PackageState, string> = {
  active: "سارية",
  expired: "منتهية",
  revoked: "ملغاة",
};

/** Reuses the listing status colours: active like published, expired like closed, revoked like suspended. */
export const packageStateClasses: Record<PackageState, string> = {
  active: "status-published",
  expired: "status-closed",
  revoked: "status-suspended",
};

/** The search URL for a page of results, keeping the search text. */
export function agencySearchHref(text: string, page: number): string {
  const params = new URLSearchParams();
  if (text) params.set("q", text);
  if (page > 1) params.set("page", String(page));
  const query = params.toString();
  return query ? `/admin/agencies?${query}` : "/admin/agencies";
}
