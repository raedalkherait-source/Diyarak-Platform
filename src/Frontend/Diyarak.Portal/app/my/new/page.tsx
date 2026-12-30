import type { Metadata } from "next";
import { notFound } from "next/navigation";
import { ListingForm, type LikeListing } from "@/components/ListingForm";
import { ServiceUnavailable } from "@/components/ServiceUnavailable";
import { isListingId } from "@/lib/contact";
import { likeListingValues, type ManagementProperty } from "@/lib/listingForm";
import { managementFetch, type ManagementListing } from "@/lib/managementApi";
import { getSessionToken } from "@/lib/session";
import { firstParams } from "@/lib/pageParams";
import { tokenSubject } from "@/lib/sessionCookies";
import { mapConfig } from "@/lib/map";

export const metadata: Metadata = { title: "إعلان جديد", robots: { index: false } };

type Props = { searchParams: Promise<{ like?: string }> };

export default async function NewListingPage({ searchParams }: Props) {
  const { like } = await firstParams(searchParams);
  const [token, contact] = await Promise.all([getSessionToken(), managementFetch<{ phoneNumber: string | null }>("/api/market/contact-phone")]);

  let from: LikeListing | null = null;
  if (like) {
    if (!isListingId(like)) notFound();
    const listing = await managementFetch<ManagementListing>(`/api/market/listings/${like}`);
    const property = listing.ok ? await managementFetch<ManagementProperty>(`/api/market/properties/${listing.value.subject.subjectId}`) : listing;
    if (!listing.ok || !property.ok) {
      if ((listing.ok ? property : listing).status === 404) notFound();
      return <ServiceUnavailable />;
    }
    from = { headline: listing.value.headline ?? "إعلان بدون عنوان", values: likeListingValues(listing.value, property.value, new Date()) };
  }

  return (
    <div className="container section narrow">
      <h1>إعلان جديد</h1>
      <p className="notice">املأ البيانات، ثم أضف الصور وانشر الإعلان في الخطوة التالية. الحقول المعلّمة بـ * إلزامية.</p>
      <ListingForm key={like ?? ""} mapConfig={mapConfig()} owner={(token && tokenSubject(token)) ?? ""} contactPhone={contact.ok ? contact.value.phoneNumber : null} like={from} />
    </div>
  );
}
