import { formatArea, formatFloor, formatNumber } from "./format";
import {
  categoryLabels,
  commercialSubtypeLabels,
  finishingLevelLabels,
  governorateLabels,
  label,
  legalTitleLabels,
  transactionIntentLabels,
} from "./labels";
import type { ManagementProperty } from "./listingForm";
import type { ListingPrice } from "./types";

/** One decision from the moderation log, as GET /api/moderation/log returns it. */
export interface ModerationLogItem {
  id: string;
  occurredAt: string;
  moderatorEmail: string | null;
  action: string;
  subjectType: string;
  subjectId: string;
  note: string | null;
  details: string | null;
}

export interface ModerationListing {
  listingId: string;
  status: string;
  publisherUserId: string;
  headline: string | null;
  transactionIntent: string | null;
  price: ListingPrice | null;
  moderationNote: string | null;
  closureReason: string | null;
  /** Set while the owner of a suspended listing waits for a review; the API lists these first (ADR-0093). */
  reviewRequestedAt: string | null;
}

export interface ModerationReport {
  reportId: string;
  reason: string;
  comment: string | null;
  createdAt: string;
}

/** What an owner changed after publication and no moderator has looked at yet (ADR-0204). */
export interface ListingChanges {
  what: string[];
  previousHeadline: string | null;
  firstAt: string;
  lastAt: string;
}

const listingChangeLabels: Record<string, string> = {
  Headline: "العنوان",
  Offer: "نوع العرض أو صفة المعلن",
  Photos: "صور جديدة",
  Description: "الوصف",
  Property: "نوع العقار أو موقعه أو وضعه القانوني",
};

export function changesText(changes: ListingChanges): string {
  return changes.what.map((what) => label(listingChangeLabels, what)).join("، ");
}

/** GET /api/moderation/listings/{id}: the listing as it is now, in any status (ADR-0091). */
export interface ModerationListingDetail {
  listing: ModerationListing;
  openReports: ModerationReport[];
  property: ManagementProperty | null;
  photos: { photoId: string; position: number; url: string }[];
  history: ModerationLogItem[];
  changes: ListingChanges | null;
  description: string | null;
  /** Paid featured time that passed while the listing has been suspended (ADR-0274). */
  featuredHoursPassed: number;
  /** A stopped account had the number of this publisher (ADR-0311). */
  publisherUsesStoppedNumber: boolean;
  /** Listings of other accounts with the same photos (ADR-0313). */
  photoCopies: PhotoCopy[];
  /** Stopped accounts that had the same photos. */
  stoppedPhotos: { userId: string; email: string | null }[];
  /** Other listings of the publisher with the same photos (ADR-0319). */
  ownCopies: OwnPhotoCopy[];
}

export interface OwnPhotoCopy {
  listingId: string;
  headline: string | null;
  status: string;
  /** By moderators, also when the owner has withdrawn it since. */
  takenDown: boolean;
  photos: number;
}

export interface PhotoCopy {
  listingId: string;
  headline: string | null;
  status: string;
  publisherUserId: string;
  publisherStopped: boolean;
  photos: number;
}

/** How many suspended listings wait for the review their owner asked for. */
export function awaitingReviewCount(listings: readonly Pick<ModerationListing, "reviewRequestedAt">[]): number {
  return listings.filter((listing) => listing.reviewRequestedAt !== null).length;
}

/** The moderator's review page for a listing; the public page is gone once a listing is suspended. */
export function moderationListingHref(listingId: string): string {
  return `/admin/listings/${listingId}`;
}

/** Same-origin path of a photo for moderators; it works for every status, unlike the public media path. */
export function moderationPhotoSrc(listingId: string, photoId: string): string {
  return `/admin/photo/${encodeURIComponent(listingId)}/${encodeURIComponent(photoId)}`;
}

function count(value: unknown): string {
  return typeof value === "number" ? formatNumber(value) : "";
}

/** The facts a moderator checks against the reports, in the public page's order; empty facts are left out. */
export function moderationFacts(listing: ModerationListing, property: ManagementProperty | null): Array<[string, string]> {
  const address = property?.address;
  const facts: Array<[string, string]> = [
    ["نوع العرض", label(transactionIntentLabels, listing.transactionIntent)],
    ["نوع العقار", property ? label(categoryLabels, property.category) : ""],
    ["النوع التجاري", property ? label(commercialSubtypeLabels, property.commercialSubtype) : ""],
    ["المحافظة", address ? label(governorateLabels, address.governorate) : ""],
    ["المدينة والحي", address ? [address.district, address.city].filter(Boolean).join("، ") : ""],
    ["العنوان", address ? [address.street, address.houseNumber].filter(Boolean).join(" ") : ""],
    ["المساحة", formatArea(property?.livingArea ?? null)],
    ["عدد الغرف", count(property?.totalRooms)],
    ["غرف النوم", count(property?.bedroomCount)],
    ["الحمامات", count(property?.bathroomCount)],
    ["الطابق", property ? formatFloor(property.floorNumber, property.buildingFloorCount) : ""],
    ["الوضع القانوني", property ? label(legalTitleLabels, property.legalTitleType) : ""],
    ["الإكساء", property ? label(finishingLevelLabels, property.finishingLevel) : ""],
    ["سنة البناء", typeof property?.constructionYear === "number" ? String(property.constructionYear) : ""],
    ["مواقف السيارات", count(property?.parkingSpaceCount)],
  ];
  return facts.filter(([, value]) => value.length > 0);
}
