import Image from "next/image";
import Link from "next/link";
import { ConvertedPrice } from "@/components/ExchangeRate";
import { formatArea, formatFloor, formatLocation, formatPrice, negotiableText, photoSrc } from "@/lib/format";
import { categoryLabels, commercialSubtypeLabels, label, transactionIntentLabels } from "@/lib/labels";
import { cardPhotoSizes } from "@/lib/photoPreview";
import { priceChange } from "@/lib/priceChange";
import { pricePerMeterText } from "@/lib/pricePerMeter";
import type { PublicListing } from "@/lib/types";

interface ListingCardProps {
  listing: PublicListing;
  priority?: boolean;
  /** How wide the photo is shown, where the grid differs from the search page's. */
  sizes?: string;
  /** In results sorted by it: without the number the order would look random (ADR-0230). */
  showMeterPrice?: boolean;
}

export function ListingCard({ listing, priority = false, sizes = cardPhotoSizes, showMeterPrice = false }: ListingCardProps) {
  const cover = listing.photos[0];
  const property = listing.property;
  const change = listing.savedPrice ? priceChange(listing.savedPrice, listing.price) : null;
  const meterPrice = showMeterPrice ? pricePerMeterText(listing.price, property.livingArea) : "";
  const facts = [
    label(commercialSubtypeLabels, property.commercialSubtype) || label(categoryLabels, property.category),
    formatArea(property.livingArea),
    property.bedroomCount !== null ? `${property.bedroomCount} غرف نوم` : "",
    formatFloor(property.floorNumber, null),
  ].filter(Boolean);

  return (
    <article className={listing.featured ? "card featured" : "card"}>
      <Link href={`/listings/${listing.listingId}`} aria-hidden="true" tabIndex={-1}>
        <div className="card-media">
          {cover ? (
            <Image
              src={photoSrc(listing.listingId, cover.photoId)}
              alt={listing.headline}
              fill
              loading={priority ? "eager" : "lazy"}
              sizes={sizes}
            />
          ) : (
            <div className="placeholder">لا توجد صور</div>
          )}
          <span className="badge">{label(transactionIntentLabels, listing.context.transactionIntent)}</span>
          {listing.featured ? <span className="featured-badge">★ مميز</span> : null}
          {listing.photos.length > 1 ? <span className="photo-count">{listing.photos.length} صور</span> : null}
        </div>
      </Link>
      <div className="card-body">
        <div className="price">{formatPrice(listing.price)}</div>
        {negotiableText(listing.price) ? <p className="price-change">{negotiableText(listing.price)}</p> : null}
        <ConvertedPrice price={listing.price} />
        {meterPrice ? <p className="price-change">سعر المتر: {meterPrice}</p> : null}
        {change ? <p className={change.lower ? "price-change lower" : "price-change"}>{change.text}</p> : null}
        <h3 className="card-title">
          <Link href={`/listings/${listing.listingId}`}>{listing.headline}</Link>
        </h3>
        <div className="location">{formatLocation(property.location)}</div>
        <div className="facts">
          {facts.map((fact) => (
            <span key={fact}>{fact}</span>
          ))}
        </div>
      </div>
    </article>
  );
}
