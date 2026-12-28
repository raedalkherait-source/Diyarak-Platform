import type { Metadata } from "next";
import Link from "next/link";
import { availableFromText } from "@/lib/availability";
import { notFound } from "next/navigation";
import { ContactButton } from "@/components/ContactButton";
import { EndedListing } from "@/components/EndedListing";
import { FavoriteButton } from "@/components/FavoriteButton";
import { ViewBeacon } from "@/components/ViewBeacon";
import { ApproximateAreaMap } from "@/components/ListingMaps";
import { mapConfig } from "@/lib/map";
import { Gallery } from "@/components/Gallery";
import { ReportListing } from "@/components/ReportListing";
import { CompareToggle } from "@/components/CompareListings";
import { ShareButtons } from "@/components/ShareButtons";
import { RecentlyViewedRecorder, RecentlyViewedList } from "@/components/RecentlyViewed";
import { ConvertedPrice } from "@/components/ExchangeRate";
import { ListingNotes } from "@/components/ListingNotes";
import { NeighborhoodInfo } from "@/components/NeighborhoodInfo";
import { RelatedListings } from "@/components/RelatedListings";
import { ServiceUnavailable } from "@/components/ServiceUnavailable";
import { getListing, getListingClosure, getPriceReport, orNull, orUnavailable, unavailable, type PriceReportEntry } from "@/lib/api";
import { endedListingTitles, endedProperty } from "@/lib/endedListing";
import { listingAge } from "@/lib/listingAge";
import { reportedDistrict } from "@/lib/placeName";
import { medianPerMeterText, pricePerMeterText } from "@/lib/pricePerMeter";
import { breadcrumbStructuredData, linkPreviewPhoto, listingStructuredData, serviceUnavailableMetadata, textStart } from "@/lib/seo";
import { jsonForScript, siteUrl } from "@/lib/site";
import type { PublicListing } from "@/lib/types";
import { formatArea, formatFloor, formatLocation, formatNumber, formatPrice, negotiableText } from "@/lib/format";
import {
  categoryLabels,
  commercialSubtypeLabels,
  featureLabels,
  finishingLevelLabels,
  governorateLabels,
  label,
  legalTitleLabels,
  publishingRoleLabels,
  transactionIntentLabels,
} from "@/lib/labels";

type Props = { params: Promise<{ id: string }> };

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const { id } = await params;
  const listing = await orUnavailable(getListing(id));
  if (listing === unavailable) return serviceUnavailableMetadata;
  if (!listing) return endedListingMetadata(id);

  const preview = linkPreviewPhoto(listing);
  const loc = listing.property.location;
  const area = listing.property.livingArea ? formatArea(listing.property.livingArea) : "";
  const rooms = listing.property.bedroomCount !== null ? `${listing.property.bedroomCount} غرف نوم` : "";
  const parts = [formatPrice(listing.price), formatLocation(loc), area, rooms].filter(Boolean);
  const description = [...parts, textStart(listing.description ?? "", 110)].filter(Boolean).join(" — ");
  const pageUrl = `${siteUrl()}/listings/${listing.listingId}`;

  return {
    title: listing.headline,
    description,
    alternates: { canonical: `/listings/${listing.listingId}` },
    openGraph: {
      title: `${listing.headline} | ديارك`,
      description,
      url: pageUrl,
      siteName: "ديارك",
      locale: "ar_SY",
      type: "article",
      images: preview ? [{ url: preview, alt: listing.headline }] : [],
    },
    twitter: {
      card: preview ? "summary_large_image" : "summary",
      title: listing.headline,
      description,
      images: preview ? [preview] : [],
    },
  };
}

/** The page of a sold or rented listing is for those who have its link, not for search engines (ADR-0113). */
async function endedListingMetadata(id: string): Promise<Metadata> {
  const closure = await orUnavailable(getListingClosure(id));
  if (closure === unavailable) return serviceUnavailableMetadata;
  if (!closure) notFound();
  return {
    title: endedListingTitles[closure.reason],
    description: `${endedProperty(closure)}. شاهد عقارات مشابهة ما زالت متاحة على ديارك.`,
    robots: { index: false },
  };
}

export default async function ListingPage({ params }: Props) {
  const { id } = await params;
  const listing = await orUnavailable(getListing(id));
  if (listing === unavailable) return <ServiceUnavailable />;
  if (!listing) {
    const closure = await orUnavailable(getListingClosure(id));
    if (closure === unavailable) return <ServiceUnavailable />;
    if (!closure) notFound();
    return <EndedListing closure={closure} />;
  }

  const property = listing.property;
  const governorate = label(governorateLabels, property.location.governorate);

  const age = listingAge(listing);
  const perMeter = pricePerMeterText(listing.price, property.livingArea);
  // To compare with; the page does without it when the report cannot be loaded.
  const [report, districtReport] = perMeter && property.location.governorate
    ? await Promise.all([
        orNull(getPriceReport()),
        property.location.district ? orNull(getPriceReport(property.location.governorate)) : null,
      ])
    : [null, null];
  const medianIn = (entries: PriceReportEntry[], place: string | null) =>
    medianPerMeterText(entries, {
      place,
      category: property.category,
      transactionIntent: listing.context.transactionIntent,
      currency: listing.price.currency,
    });
  const median = medianIn(report?.entries ?? [], property.location.governorate);
  const districtEntries = districtReport?.entries ?? [];
  const districtMedian = medianIn(districtEntries, reportedDistrict(districtEntries, property.location.district));

  const facts: Array<[string, string]> = [
    ["نوع العقار", label(categoryLabels, property.category)],
    ["النوع التجاري", label(commercialSubtypeLabels, property.commercialSubtype)],
    ["المساحة", formatArea(property.livingArea)],
    ["سعر المتر", perMeter],
    [`السعر الوسيط للمتر في ${property.location.district}`, districtMedian],
    [`السعر الوسيط للمتر في ${governorate}`, median],
    ["عدد الغرف", property.totalRooms !== null ? formatNumber(property.totalRooms) : ""],
    ["غرف النوم", property.bedroomCount !== null ? formatNumber(property.bedroomCount) : ""],
    ["الحمامات", property.bathroomCount !== null ? formatNumber(property.bathroomCount) : ""],
    ["الطابق", formatFloor(property.floorNumber, property.buildingFloorCount)],
    ["الوضع القانوني", label(legalTitleLabels, property.legalTitleType)],
    ["الإكساء", label(finishingLevelLabels, property.finishingLevel)],
    ["سنة البناء", property.constructionYear !== null ? String(property.constructionYear) : ""],
    ["مواقف السيارات", property.parkingSpaceCount !== null ? formatNumber(property.parkingSpaceCount) : ""],
    ["متاح من", availableFromText(listing.availableFromDate, new Date())],
  ].filter((fact): fact is [string, string] => Boolean(fact[1]));

  return (
    <div className="container">
      <script type="application/ld+json" dangerouslySetInnerHTML={{ __html: jsonForScript(listingStructuredData(listing)) }} />
      <script type="application/ld+json" dangerouslySetInnerHTML={{ __html: jsonForScript(breadcrumbStructuredData([
        { name: "الرئيسية", href: "/" },
        ...(property.location.governorate ? [{ name: governorate, href: `/search?governorate=${encodeURIComponent(property.location.governorate)}` }] : []),
        { name: listing.headline },
      ])) }} />
      <nav className="breadcrumbs" aria-label="مسار التنقل">
        <Link href="/">الرئيسية</Link>
        <span>›</span>
        {property.location.governorate ? (
          <>
            <Link href={`/search?governorate=${encodeURIComponent(property.location.governorate)}`}>{governorate}</Link>
            <span>›</span>
          </>
        ) : null}
        <span>{listing.headline}</span>
      </nav>

      <div className="detail">
        <div>
          <Gallery id={listing.listingId} photos={listing.photos} title={listing.headline} />
          <h1>{listing.headline}</h1>
          <div className="location">
            {[formatLocation(property.location), governorate !== property.location.city ? governorate : ""]
              .filter(Boolean)
              .join(" — ")}
          </div>
          {age ? <p className="notice">{age}</p> : null}
          <FavoriteButton listingId={listing.listingId} />
          <CompareToggle id={listing.listingId} headline={listing.headline} price={formatPrice(listing.price)} />
          <ViewBeacon listingId={listing.listingId} />
          <RecentlyViewedRecorder id={listing.listingId} headline={listing.headline} price={formatPrice(listing.price)} />

          <div className="mobile-only spaced-top">
            <ContactPanel listing={listing} docked />
          </div>

          <section className="panel spaced-top">
            <h2>تفاصيل العقار</h2>
            <dl className="facts-table">
              {facts.map(([name, value]) => (
                <div key={name}>
                  <dt>{name}</dt>
                  <dd>{value}</dd>
                </div>
              ))}
            </dl>
          </section>

          {listing.description ? (
            <section className="panel">
              <h2>الوصف</h2>
              <p className="listing-description" dir="auto">{listing.description}</p>
            </section>
          ) : null}

          {property.location.approximate ? (
            <ApproximateAreaMap config={mapConfig()} area={property.location.approximate} />
          ) : null}

          <ShareButtons url={`${siteUrl()}/listings/${listing.listingId}`} title={listing.headline} />

          <ReportListing listingId={listing.listingId} />

          {property.features.length > 0 ? (
            <section className="panel">
              <h2>المزايا</h2>
              <ul className="chips" role="list">
                {property.features.map((feature) => (
                  <li key={feature}>{label(featureLabels, feature)}</li>
                ))}
              </ul>
            </section>
          ) : null}

          <ListingNotes listingId={listing.listingId} />

          <NeighborhoodInfo
            governorate={property.location.governorate}
            district={property.location.district}
            transactionIntent={listing.context.transactionIntent}
            propertyCategory={property.category}
            area={property.livingArea}
          />

          <RelatedListings
            listingId={listing.listingId}
            governorate={property.location.governorate}
            category={property.category}
            transactionIntent={listing.context.transactionIntent}
          />

          <RecentlyViewedList excludeId={listing.listingId} />
        </div>

        <aside className="desktop-only" aria-label="معلومات التواصل">
          <ContactPanel listing={listing} />
        </aside>
      </div>
    </div>
  );
}

function ContactPanel({ listing, docked }: { listing: PublicListing; docked?: boolean }) {
  return (
    <div className="panel">
      <div className="notice">{label(transactionIntentLabels, listing.context.transactionIntent)}</div>
      <div className="price price-hero">{formatPrice(listing.price)}</div>
      {negotiableText(listing.price) ? <p className="price-change">{negotiableText(listing.price)}</p> : null}
      <ConvertedPrice price={listing.price} />
      {listing.agency ? (
        <p className="notice">
          المعلن:{" "}
          <Link href={`/agencies/${listing.agency.agencyId}`}>{listing.agency.name}</Link>
          {listing.agency.verified ? <span className="verified-badge" title="مكتب موثّق من ديارك"> ✓ موثّق</span> : null}
        </p>
      ) : (
        <p className="notice">المعلن: {label(publishingRoleLabels, listing.context.publishingRole)}</p>
      )}
      {listing.contact ? (
        <ContactButton subject={{ listing: listing.listingId }} headline={listing.headline} dockedPrice={docked ? formatPrice(listing.price) : undefined} />
      ) : (
        <p className="notice">لم يحدد المعلن طريقة تواصل بعد.</p>
      )}
    </div>
  );
}
