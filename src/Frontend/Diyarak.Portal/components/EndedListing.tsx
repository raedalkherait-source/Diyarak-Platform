import Link from "next/link";
import { endedListingTitles, endedProperty, similarListingsHref } from "@/lib/endedListing";
import type { PublicListingClosure } from "@/lib/types";
import { RecentlyViewedList } from "./RecentlyViewed";
import { RelatedListings } from "./RelatedListings";

/**
 * What the page of a sold or rented listing says instead of "not found" (ADR-0113). It shows nothing
 * else of the listing, because its owner ended it.
 */
export function EndedListing({ closure }: { closure: PublicListingClosure }) {
  return (
    <div className="container section">
      <div className="ended-listing">
        <h1>{endedListingTitles[closure.reason]}</h1>
        <p>{endedProperty(closure)} — انتهى هذا الإعلان، ولم تعد تفاصيله متاحة.</p>
        <Link className="button" href={similarListingsHref(closure)}>ابحث عن عقار مشابه</Link>
      </div>
      <RelatedListings
        listingId={closure.listingId}
        governorate={closure.governorate}
        category={closure.propertyCategory}
        transactionIntent={closure.transactionIntent}
      />
      <RecentlyViewedList excludeId={closure.listingId} />
    </div>
  );
}
