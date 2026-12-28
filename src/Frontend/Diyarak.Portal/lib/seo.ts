import type { PhotoOwner } from "@/lib/photoOrder";
import type { Metadata } from "next";
import { textFor } from "./pageParams";
import { siteUrl } from "./site";
import type { PublicListing } from "./types";
import { photoSrc } from "./format";
import { categoryLabels, governorateLabels, label, transactionIntentLabels } from "./labels";
import { linkPreviewPhotoWidth } from "./photoPreview";

/** Search pages with only these filters are useful landing pages; others are not indexed. */
const landingFilters: Record<string, Record<string, string>> = {
  transactionIntent: transactionIntentLabels,
  propertyCategory: categoryLabels,
  governorate: governorateLabels,
};

export function isIndexableSearch(params: Record<string, string | string[] | undefined>): boolean {
  for (const [key, value] of Object.entries(params)) {
    if (value === undefined || value === "") continue;
    if (key === "page") {
      if (value !== "1") return false;
      continue;
    }
    const known = textFor(landingFilters, key);
    if (!known || Array.isArray(value) || !Object.hasOwn(known, value)) return false;
  }
  return true;
}

/** The one address of a landing page of the search, whatever the order of the filters in a link (ADR-0217). */
export function searchLandingHref(params: Record<string, string | string[] | null | undefined>): string {
  const query = new URLSearchParams();
  for (const [key, labels] of Object.entries(landingFilters)) {
    const value = params[key];
    if (typeof value === "string" && Object.hasOwn(labels, value)) query.set(key, value);
  }
  return query.size > 0 ? `/search?${query}` : "/search";
}

/**
 * What search engines are told about a page that lists something. Each page worth finding names itself as its
 * address; naming the page without filters instead would hide it (ADR-0217). The others are not indexed.
 */
export function listPageMetadata(input: { title: string; description: string; path: string; indexable: boolean }): Metadata {
  return {
    title: input.title,
    description: input.description,
    openGraph: { title: `${input.title} — ديارك`, description: input.description },
    ...(input.indexable ? { alternates: { canonical: input.path } } : { robots: { index: false, follow: true } }),
  };
}

/** schema.org BreadcrumbList for structured navigation. */
export function breadcrumbStructuredData(items: Array<{ name: string; href?: string }>): Record<string, unknown> {
  return {
    "@context": "https://schema.org",
    "@type": "BreadcrumbList",
    itemListElement: items.map((item, i) => ({
      "@type": "ListItem",
      position: i + 1,
      name: item.name,
      ...(item.href ? { item: `${siteUrl()}${item.href}` } : {}),
    })),
  };
}

/** schema.org WebSite with SearchAction for sitelinks search box. */
export function websiteStructuredData(): Record<string, unknown> {
  const base = siteUrl();
  return {
    "@context": "https://schema.org",
    "@type": "WebSite",
    name: "ديارك",
    url: base,
    potentialAction: {
      "@type": "SearchAction",
      target: { "@type": "EntryPoint", urlTemplate: `${base}/search?district={search_term_string}` },
      "query-input": "required name=search_term_string",
    },
  };
}

/** schema.org Organization for the site. */
export function organizationStructuredData(): Record<string, unknown> {
  const base = siteUrl();
  return {
    "@context": "https://schema.org",
    "@type": "Organization",
    name: "ديارك",
    url: base,
    logo: `${base}/icon-192.png`,
    description: "منصة العقارات في سوريا — شقق وبيوت ومحلات للبيع والإيجار.",
    areaServed: { "@type": "Country", name: "سوريا" },
  };
}

/** schema.org FAQPage for the FAQ page — enables Google rich results. */
export function faqStructuredData(items: Array<{ question: string; answer: string }>): Record<string, unknown> {
  return {
    "@context": "https://schema.org",
    "@type": "FAQPage",
    mainEntity: items.map((item) => ({
      "@type": "Question",
      name: item.question,
      acceptedAnswer: { "@type": "Answer", text: item.answer },
    })),
  };
}

/**
 * The photo that WhatsApp and others show for a shared listing: a resized copy of the cover. WhatsApp
 * may show no preview when it has 600 KB or more, and an upload can have 10 MB.
 */
export function linkPreviewPhoto(listing: PublicListing): string | null {
  return coverPreview(listing.listingId, listing.photos, "listings");
}

/** The same for a listing, a project or a contractor (ADR-0209, ADR-0215). */
export function coverPreview(id: string, photos: { photoId: string }[], owner: PhotoOwner): string | null {
  const cover = photos[0];
  return cover ? `${photoSrc(id, cover.photoId, owner)}?w=${linkPreviewPhotoWidth}` : null;
}

/** The codes of UN/CEFACT for a month, a year and a day. */
const rentUnits: Record<string, string> = { Month: "MON", Year: "ANN", Day: "DAY" };

/** schema.org RealEstateListing for a public listing page. */
export function listingStructuredData(listing: PublicListing): Record<string, unknown> {
  const url = `${siteUrl()}/listings/${listing.listingId}`;
  const location = listing.property.location;

  const data: Record<string, unknown> = {
    "@context": "https://schema.org",
    "@type": "RealEstateListing",
    name: listing.headline,
    ...(listing.description ? { description: listing.description } : {}),
    ...(listing.publishedAt ? { datePosted: listing.publishedAt } : {}),
    url,
    image: listing.photos.map((photo) => `${siteUrl()}${photoSrc(listing.listingId, photo.photoId)}`),
    contentLocation: {
      "@type": "Place",
      address: {
        "@type": "PostalAddress",
        addressCountry: "SY",
        addressLocality: location.city,
        ...(location.governorate ? { addressRegion: label(governorateLabels, location.governorate) } : {}),
        ...(location.district ? { streetAddress: location.district } : {}),
      },
    },
  };

  if (!listing.price.isOnRequest && listing.price.amount !== null && listing.price.currency) {
    const rentUnit = listing.price.rentPeriod ? rentUnits[listing.price.rentPeriod] : undefined;
    data.offers = {
      "@type": "Offer",
      ...(rentUnit
        // Without its unit a yearly rent would look like the price of the property (ADR-0224).
        ? { priceSpecification: { "@type": "UnitPriceSpecification", price: listing.price.amount, priceCurrency: listing.price.currency, unitCode: rentUnit } }
        : { price: listing.price.amount, priceCurrency: listing.price.currency }),
      availability: "https://schema.org/InStock",
      url,
    };
  }

  return data;
}

/** The first words of a text on one line, cut between two words. */
export function textStart(text: string, length: number): string {
  const line = text.replace(/\s+/g, " ").trim();
  if (line.length <= length) return line;
  const cut = line.lastIndexOf(" ", length);
  // Without a space, never half of a character that takes two places.
  return `${cut > 0 ? line.slice(0, cut) : line.slice(0, length).replace(/[\uD800-\uDBFF]$/, "")}…`;
}

/** Metadata while the API is unavailable: a neutral title that must never be indexed. */
export const serviceUnavailableMetadata: Metadata = {
  title: "الخدمة غير متاحة مؤقتاً",
  robots: { index: false, follow: false },
};

/** Canonical, Open Graph and Twitter metadata shared by public entity pages (agencies, projects). */
export function entityPageMetadata(input: {
  title: string;
  description: string;
  path: string;
  type?: "website" | "profile";
  indexable?: boolean;
  /** A photo for shared links. */
  image?: string | null;
}): Metadata {
  const url = `${siteUrl()}${input.path}`;
  return {
    title: input.title,
    description: input.description,
    alternates: { canonical: input.path },
    openGraph: {
      title: input.title,
      description: input.description,
      url,
      siteName: "ديارك",
      locale: "ar_SY",
      type: input.type ?? "website",
      ...(input.image ? { images: [{ url: input.image, alt: input.title }] } : {}),
    },
    twitter: {
      card: input.image ? "summary_large_image" : "summary",
      title: input.title,
      description: input.description,
      ...(input.image ? { images: [input.image] } : {}),
    },
    ...(input.indexable === false ? { robots: { index: false, follow: true } } : {}),
  };
}
