import { formatPrice } from "./format";
import { priceChange } from "./priceChange";
import { closureReasonLabels } from "./status";
import type { ListingPrice } from "./types";

/** What the bell on the account page shows. */
export interface Notification {
  /** Tells what was read already. News of the same thing needs an id of its own (ADR-0257). */
  id: string;
  title: string;
  message: string;
  href: string;
}

/** The fields of `/api/market/saved-searches` that the bell needs. */
export interface SearchNews {
  searchId: string;
  name: string;
  lastSeenAt: string;
  newListingCount: number;
  newListingCountCapped: boolean;
}

export interface ReviewNewsItem {
  reviewId: string;
  subjectType: string;
  subjectId: string;
  subjectName: string;
  rating: number;
  at: string;
}

/** What `/api/market/reviews/news` returns. */
export interface ReviewNews {
  received: ReviewNewsItem[];
  answers: ReviewNewsItem[];
}

/** What `/api/market/favorites/news` returns (ADR-0258). */
export interface FavoriteNews {
  priceChanges: { listingId: string; headline: string; savedPrice: ListingPrice; price: ListingPrice }[];
  ended: { listingId: string; headline: string; reason: "Sold" | "Rented" }[];
}

const pageOf = ({ subjectType, subjectId }: ReviewNewsItem) => `/${subjectType === "Agency" ? "agencies" : "contractors"}/${subjectId}#reviews`;

export function notificationsFrom(searches: SearchNews[], reviews: ReviewNews, favorites: FavoriteNews): Notification[] {
  return [
    ...reviews.received.map((item) => ({
      id: `review-${item.reviewId}`,
      title: `تقييم جديد: ${item.rating} من 5`,
      message: `عن ${item.subjectName}. اقرأه ورُدّ عليه.`,
      href: pageOf(item),
    })),
    ...reviews.answers.map((item) => ({
      id: `answer-${item.reviewId}-${item.at}`,
      title: "رد على تقييمك",
      message: `من ${item.subjectName}`,
      href: pageOf(item),
    })),
    ...favorites.priceChanges.map(({ listingId, headline, savedPrice, price }) => ({
      id: `price-${listingId}-${price.amount}-${price.currency}-${price.rentPeriod}`,
      title: headline,
      message: `${priceChange(savedPrice, price).text}. السعر الآن: ${formatPrice(price)}`,
      href: `/listings/${listingId}`,
    })),
    ...favorites.ended.map(({ listingId, headline, reason }) => ({
      id: `ended-${listingId}`,
      title: headline,
      message: `إعلان حفظته: ${closureReasonLabels[reason]}`,
      href: `/listings/${listingId}`,
    })),
    ...searches.filter((search) => search.newListingCount > 0).map((search) => ({
      id: `search-${search.searchId}-${search.lastSeenAt}-${search.newListingCount}`,
      title: search.name,
      message: `إعلانات جديدة: ${search.newListingCount}${search.newListingCountCapped ? "+" : ""}`,
      href: "/my/searches",
    })),
  ];
}
